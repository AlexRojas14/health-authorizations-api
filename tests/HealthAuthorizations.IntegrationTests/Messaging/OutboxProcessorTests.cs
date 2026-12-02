using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Infrastructure;
using HealthAuthorizations.Infrastructure.Diagnostics;
using HealthAuthorizations.Infrastructure.Messaging;
using HealthAuthorizations.Infrastructure.Messaging.Outbox;
using HealthAuthorizations.Infrastructure.Persistence;
using HealthAuthorizations.IntegrationTests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HealthAuthorizations.IntegrationTests.Messaging;

/// <summary>
/// Own database for the processor tests: the processor publishes every pending message, so
/// sharing the outbox with tests that run in parallel would make both sides flaky.
/// </summary>
public sealed class OutboxProcessorDatabase(SqlServerFixture sql) : IAsyncLifetime
{
    public string ConnectionString { get; private set; } = string.Empty;

    public ApplicationDbContext CreateDbContext() => sql.CreateDbContext(connectionString: ConnectionString);

    public async ValueTask InitializeAsync() =>
        ConnectionString = await sql.CreateDatabaseAsync("OutboxProcessorTests");

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

/// <summary>
/// Runs the real processor against SQL Server with a fake broker and a manual clock, so
/// retries and leases are checked without waiting and without depending on machine speed.
/// Tests of this class run one at a time and each one starts with an empty outbox.
/// </summary>
public sealed class OutboxProcessorTests(OutboxProcessorDatabase database)
    : IClassFixture<OutboxProcessorDatabase>, IAsyncLifetime
{
    private readonly FakePublisher _publisher = new();
    private readonly ManualClock _clock = new(DateTimeOffset.UtcNow);
    private ServiceProvider? _services;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PendingMessages_ArePublishedOnceAndMarkedAsProcessed()
    {
        var messages = await InsertAsync(3);

        await ProcessAsync();
        await ProcessAsync();

        foreach (var message in messages)
        {
            _publisher.CountOf(message.Id).ShouldBe(1);
            var stored = await FindAsync(message.Id);
            stored.ProcessedAt.ShouldBe(_clock.GetUtcNow());
            stored.LockedUntil.ShouldBeNull();
            stored.Attempts.ShouldBe(0);
        }
    }

    [Fact]
    public async Task FailedPublish_IsRetriedLaterWithBackoff()
    {
        var message = (await InsertAsync(1))[0];
        _publisher.FailFor(message.Id);

        await ProcessAsync();

        var failed = await FindAsync(message.Id);
        failed.ProcessedAt.ShouldBeNull();
        failed.Attempts.ShouldBe(1);
        failed.LastError.ShouldNotBeNull().ShouldContain("broker unavailable");
        failed.NextAttemptAt.ShouldBe(_clock.GetUtcNow().AddSeconds(2)); // 2^1 seconds
        failed.LockedUntil.ShouldBeNull();

        // Not due yet: the next cycle leaves it alone even though the broker is back.
        _publisher.Recover(message.Id);
        await ProcessAsync();
        (await FindAsync(message.Id)).ProcessedAt.ShouldBeNull();

        // Once due, it is published.
        _clock.Advance(TimeSpan.FromSeconds(3));
        await ProcessAsync();
        (await FindAsync(message.Id)).ProcessedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task RepeatedFailures_BackOffExponentiallyUpToTheLimit()
    {
        var message = (await InsertAsync(1))[0];
        _publisher.FailFor(message.Id);

        var delays = new List<TimeSpan>();
        for (var attempt = 0; attempt < 10; attempt++)
        {
            await ProcessAsync();
            var stored = await FindAsync(message.Id);
            delays.Add(stored.NextAttemptAt - _clock.GetUtcNow());
            _clock.Advance(stored.NextAttemptAt - _clock.GetUtcNow());
        }

        delays.Select(d => d.TotalSeconds).ShouldBe([2, 4, 8, 16, 32, 64, 128, 256, 300, 300]);
        (await FindAsync(message.Id)).Attempts.ShouldBe(10);
    }

    [Fact]
    public async Task MessageLeasedByAnotherInstance_IsSkippedUntilTheLeaseExpires()
    {
        var message = (await InsertAsync(1))[0];
        await UpdateAsync(message.Id, m => m.LockedUntil = _clock.GetUtcNow().AddMinutes(5));

        await ProcessAsync();
        _publisher.CountOf(message.Id).ShouldBe(0);

        // The other instance died: once its lease expires the message is taken over.
        _clock.Advance(TimeSpan.FromMinutes(6));
        await ProcessAsync();
        _publisher.CountOf(message.Id).ShouldBe(1);
    }

    [Fact]
    public async Task ConcurrentProcessors_NeverPublishTheSameMessageTwice()
    {
        var messages = await InsertAsync(20);

        var published = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ProcessAsync()));
        await ProcessAsync();

        published.Sum().ShouldBe(20);
        messages.ShouldAllBe(m => _publisher.CountOf(m.Id) == 1);
    }

    [Fact]
    public async Task Publish_ContinuesTheTraceOfTheRequestThatCausedIt()
    {
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == HealthAuthorizationsTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(listener);
        var requestTraceId = ActivityTraceId.CreateRandom();
        var message = (await InsertAsync(1, $"00-{requestTraceId}-{ActivitySpanId.CreateRandom()}-01"))[0];

        await ProcessAsync();

        _publisher.TraceOf(message.Id).ShouldBe(requestTraceId.ToString());
    }

    [Fact]
    public async Task Metrics_CountPublishedAndFailedMessagesAndTheirLag()
    {
        await InsertAsync(2);
        var failing = (await InsertAsync(1))[0];
        _publisher.FailFor(failing.Id);
        _clock.Advance(TimeSpan.FromSeconds(5));

        // Only the meters of this test's container: other test classes publish at the same time.
        var meterFactory = Services.GetRequiredService<IMeterFactory>();
        var counters = new ConcurrentDictionary<string, long>();
        var lags = new ConcurrentBag<double>();
        using var meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Scope == meterFactory)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            },
        };
        meterListener.SetMeasurementEventCallback<long>((instrument, value, _, _) =>
            counters.AddOrUpdate(instrument.Name, value, (_, total) => total + value));
        meterListener.SetMeasurementEventCallback<double>((_, value, _, _) => lags.Add(value));
        meterListener.Start();

        await ProcessAsync();

        counters.GetValueOrDefault("health_authorizations.outbox.published").ShouldBe(2);
        counters.GetValueOrDefault("health_authorizations.outbox.publish_failures").ShouldBe(1);
        lags.ShouldBe([5d, 5d], ignoreOrder: true);
    }

    [Fact]
    public async Task BackgroundService_PublishesPendingMessagesWhileTheApiRuns()
    {
        var message = (await InsertAsync(1))[0];
        var service = ActivatorUtilities.CreateInstance<OutboxBackgroundService>(Services);

        await service.StartAsync(Ct);
        try
        {
            for (var wait = 0; wait < 50 && _publisher.CountOf(message.Id) == 0; wait++)
            {
                await Task.Delay(100, Ct);
            }
        }
        finally
        {
            await service.StopAsync(Ct);
        }

        _publisher.CountOf(message.Id).ShouldBe(1);
    }

    public async ValueTask InitializeAsync()
    {
        await using var db = database.CreateDbContext();
        await db.Set<OutboxMessage>().ExecuteDeleteAsync(Ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_services is not null)
        {
            await _services.DisposeAsync();
        }
    }

    private Task<int> ProcessAsync() => Services.GetRequiredService<OutboxProcessor>().ProcessBatchAsync(Ct);

    private ServiceProvider Services => _services ??= BuildServices();

    private ServiceProvider BuildServices()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = database.ConnectionString,
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ICurrentUser>(new TestUser());
        services.AddSingleton<IEventPublisher>(_publisher);
        services.AddSingleton<TimeProvider>(_clock);
        services.AddInfrastructure(configuration);
        return services.BuildServiceProvider();
    }

    private async Task<List<OutboxMessage>> InsertAsync(int count, string? traceParent = null)
    {
        var now = _clock.GetUtcNow();
        var messages = Enumerable.Range(0, count)
            .Select(i => new OutboxMessage
            {
                Id = Guid.CreateVersion7(),
                RoutingKey = "authorization.created.v1",
                Payload = "{}",
                OccurredAt = now,
                NextAttemptAt = now,
                TraceParent = traceParent,
            })
            .ToList();

        await using var db = database.CreateDbContext();
        db.Set<OutboxMessage>().AddRange(messages);
        await db.SaveChangesAsync(Ct);
        return messages;
    }

    private async Task<OutboxMessage> FindAsync(Guid id)
    {
        await using var db = database.CreateDbContext();
        return await db.Set<OutboxMessage>().AsNoTracking().SingleAsync(m => m.Id == id, Ct);
    }

    private async Task UpdateAsync(Guid id, Action<OutboxMessage> change)
    {
        await using var db = database.CreateDbContext();
        var message = await db.Set<OutboxMessage>().SingleAsync(m => m.Id == id, Ct);
        change(message);
        await db.SaveChangesAsync(Ct);
    }

    /// <summary>Clock the test moves by hand.</summary>
    private sealed class ManualClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class TestUser : ICurrentUser
    {
        public string UserName => SqlServerFixture.TestUser;
    }

    /// <summary>Records what was published and can simulate a broker failure per message.</summary>
    private sealed class FakePublisher : IEventPublisher
    {
        private readonly ConcurrentDictionary<Guid, int> _published = new();
        private readonly ConcurrentDictionary<Guid, bool> _failing = new();
        private readonly ConcurrentDictionary<Guid, string?> _traces = new();

        /// <summary>Trace id that was current while the message was being published.</summary>
        public string? TraceOf(Guid id) => _traces.GetValueOrDefault(id);

        public int CountOf(Guid id) => _published.GetValueOrDefault(id);

        public void FailFor(Guid id) => _failing[id] = true;

        public void Recover(Guid id) => _failing.TryRemove(id, out _);

        public Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
        {
            if (_failing.ContainsKey(message.Id))
            {
                throw new InvalidOperationException("broker unavailable");
            }

            _traces[message.Id] = Activity.Current?.TraceId.ToString();
            _published.AddOrUpdate(message.Id, 1, (_, count) => count + 1);
            return Task.CompletedTask;
        }
    }
}
