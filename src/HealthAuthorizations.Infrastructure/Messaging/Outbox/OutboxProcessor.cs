using HealthAuthorizations.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HealthAuthorizations.Infrastructure.Messaging.Outbox;

/// <summary>
/// Publishes pending outbox messages. Delivery is at least once: if the process dies after
/// RabbitMQ confirmed a message but before it is marked as processed, it is sent again, so
/// consumers must ignore repeated message ids.
/// </summary>
internal sealed partial class OutboxProcessor(
    IServiceScopeFactory scopeFactory,
    IEventPublisher publisher,
    IOptions<MessagingOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger)
{
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(1);
    private readonly MessagingOptions _options = options.Value;

    /// <summary>Publishes one batch; returns how many messages were published.</summary>
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var messages = await ClaimAsync(db, cancellationToken);
        var published = 0;

        foreach (var message in messages)
        {
            try
            {
                await publisher.PublishAsync(message, cancellationToken);
                await db.Set<OutboxMessage>()
                    .Where(m => m.Id == message.Id)
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(m => m.ProcessedAt, timeProvider.GetUtcNow())
                            .SetProperty(m => m.LockedUntil, (DateTimeOffset?)null),
                        cancellationToken);
                published++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                await ScheduleRetryAsync(db, message, ex, cancellationToken);
            }
        }

        return published;
    }

    /// <summary>
    /// Takes a lease on the oldest pending messages in one atomic statement. READPAST skips
    /// rows another instance is claiming, so several API replicas can run the processor.
    /// </summary>
    private async Task<List<OutboxMessage>> ClaimAsync(ApplicationDbContext db, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        return await db.Set<OutboxMessage>()
            .FromSqlInterpolated($"""
                WITH next AS (
                    SELECT TOP ({_options.BatchSize}) *
                    FROM [OutboxMessages] WITH (ROWLOCK, UPDLOCK, READPAST)
                    WHERE [ProcessedAt] IS NULL
                      AND [NextAttemptAt] <= {now}
                      AND ([LockedUntil] IS NULL OR [LockedUntil] < {now})
                    ORDER BY [OccurredAt])
                UPDATE next SET [LockedUntil] = {now.Add(LeaseDuration)}
                OUTPUT inserted.*
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    private async Task ScheduleRetryAsync(
        ApplicationDbContext db,
        OutboxMessage message,
        Exception error,
        CancellationToken cancellationToken)
    {
        var attempts = message.Attempts + 1;
        var delay = TimeSpan.FromSeconds(Math.Min(Math.Pow(2, attempts), _options.MaxRetryDelaySeconds));
        var lastError = $"{error.GetType().Name}: {error.Message}";

        LogPublishFailed(error, message.Id, message.RoutingKey, attempts, delay.TotalSeconds);

        await db.Set<OutboxMessage>()
            .Where(m => m.Id == message.Id)
            .ExecuteUpdateAsync(
                s => s.SetProperty(m => m.Attempts, attempts)
                    .SetProperty(m => m.NextAttemptAt, timeProvider.GetUtcNow().Add(delay))
                    .SetProperty(m => m.LockedUntil, (DateTimeOffset?)null)
                    .SetProperty(m => m.LastError, lastError.Length > 1000 ? lastError[..1000] : lastError),
                cancellationToken);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Publishing outbox message {MessageId} ({RoutingKey}) failed on attempt {Attempts}; retrying in {DelaySeconds} s")]
    private partial void LogPublishFailed(Exception exception, Guid messageId, string routingKey, int attempts, double delaySeconds);
}

/// <summary>Runs the processor in the background while the API is up.</summary>
internal sealed partial class OutboxBackgroundService(
    OutboxProcessor processor,
    IOptions<MessagingOptions> options,
    ILogger<OutboxBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.PollingIntervalSeconds));
        do
        {
            try
            {
                // Keep publishing while full batches come back, then wait for the next tick.
                int published;
                do
                {
                    published = await processor.ProcessBatchAsync(stoppingToken);
                }
                while (published >= options.Value.BatchSize);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The database may be unavailable: log and try again on the next tick.
                LogCycleFailed(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox processing cycle failed")]
    private partial void LogCycleFailed(Exception exception);
}
