using System.Diagnostics;
using System.Text;
using HealthAuthorizations.Infrastructure.Messaging;
using HealthAuthorizations.Infrastructure.Messaging.Outbox;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using Testcontainers.RabbitMq;

namespace HealthAuthorizations.IntegrationTests.Messaging;

/// <summary>Disposable RabbitMQ broker shared by the tests of this class.</summary>
public sealed class RabbitMqFixture : IAsyncLifetime
{
    public const string UserName = "health";
    public const string Password = "integration-tests";

    private readonly RabbitMqContainer _container = new RabbitMqBuilder("rabbitmq:4.1-management-alpine")
        .WithUsername(UserName)
        .WithPassword(Password)
        .Build();

    public string HostName => _container.Hostname;

    public int Port => _container.GetMappedPublicPort(5672);

    public ValueTask InitializeAsync() => new(_container.StartAsync());

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    public ConnectionFactory CreateConnectionFactory() => new()
    {
        HostName = HostName,
        Port = Port,
        UserName = UserName,
        Password = Password,
    };
}

public sealed class RabbitMqPublisherTests(RabbitMqFixture broker) : IClassFixture<RabbitMqFixture>
{
    private const string Exchange = "health-authorizations.events";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PublishedMessage_ReachesABoundQueueWithItsMetadata()
    {
        await using var connection = await broker.CreateConnectionFactory().CreateConnectionAsync(Ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: Ct);
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: Ct);
        var queue = (await channel.QueueDeclareAsync(cancellationToken: Ct)).QueueName;
        await channel.QueueBindAsync(queue, Exchange, "authorization.*.v1", cancellationToken: Ct);

        var message = new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            RoutingKey = "authorization.created.v1",
            Payload = """{"type":"authorization.created","data":{"number":"AUT-2026-00000001"}}""",
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = "corr-123",
        };

        using var publishActivity = new Activity("outbox publish").SetIdFormat(ActivityIdFormat.W3C).Start();
        await using (var publisher = CreatePublisher())
        {
            await publisher.PublishAsync(message, Ct);
        }

        publishActivity.Stop();

        var delivery = await WaitForMessageAsync(channel, queue);
        delivery.RoutingKey.ShouldBe("authorization.created.v1");
        delivery.BasicProperties.MessageId.ShouldBe(message.Id.ToString());
        delivery.BasicProperties.CorrelationId.ShouldBe("corr-123");
        delivery.BasicProperties.Type.ShouldBe("authorization.created.v1");
        delivery.BasicProperties.ContentType.ShouldBe("application/json");
        delivery.BasicProperties.DeliveryMode.ShouldBe(DeliveryModes.Persistent);
        Encoding.UTF8.GetString(delivery.Body.Span).ShouldBe(message.Payload);

        // The consumer can continue the same trace.
        var traceParent = delivery.BasicProperties.Headers.ShouldNotBeNull()["traceparent"].ShouldBeOfType<byte[]>();
        Encoding.UTF8.GetString(traceParent).ShouldStartWith($"00-{publishActivity.TraceId}-");
    }

    [Fact]
    public async Task UnreachableBroker_Throws_SoTheMessageStaysInTheOutbox()
    {
        await using var publisher = CreatePublisher(port: 1);
        var message = new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            RoutingKey = "authorization.created.v1",
            Payload = "{}",
            OccurredAt = DateTimeOffset.UtcNow,
        };

        await Should.ThrowAsync<Exception>(() => publisher.PublishAsync(message, Ct));
    }

    private RabbitMqEventPublisher CreatePublisher(int? port = null) =>
        new(Options.Create(new MessagingOptions
        {
            Enabled = true,
            RabbitMq = new RabbitMqOptions
            {
                HostName = broker.HostName,
                Port = port ?? broker.Port,
                UserName = RabbitMqFixture.UserName,
                Password = RabbitMqFixture.Password,
                Exchange = Exchange,
            },
        }));

    private static async Task<BasicGetResult> WaitForMessageAsync(IChannel channel, string queue)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if (await channel.BasicGetAsync(queue, autoAck: true, Ct) is { } result)
            {
                return result;
            }

            await Task.Delay(100, Ct);
        }

        throw new TimeoutException($"No message arrived at queue {queue}.");
    }
}
