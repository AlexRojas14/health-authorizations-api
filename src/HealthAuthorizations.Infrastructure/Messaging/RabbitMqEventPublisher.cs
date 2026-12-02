using System.Diagnostics;
using System.Text;
using HealthAuthorizations.Infrastructure.Messaging.Outbox;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace HealthAuthorizations.Infrastructure.Messaging;

/// <summary>Sends an outbox message to the broker; returns only when the broker confirmed it.</summary>
internal interface IEventPublisher
{
    Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken);
}

/// <summary>
/// Publishes to a durable topic exchange with persistent messages and publisher confirms:
/// a message is marked as sent only after RabbitMQ has stored it. The connection is
/// created lazily and recovers automatically after network failures.
/// </summary>
internal sealed class RabbitMqEventPublisher(IOptions<MessagingOptions> options) : IEventPublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly RabbitMqOptions _settings = options.Value.RabbitMq;
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var channel = await GetChannelAsync(cancellationToken);
            var properties = new BasicProperties
            {
                MessageId = message.Id.ToString(),
                CorrelationId = message.CorrelationId,
                Type = message.RoutingKey,
                ContentType = "application/json",
                ContentEncoding = "utf-8",
                DeliveryMode = DeliveryModes.Persistent,
                Timestamp = new AmqpTimestamp(message.OccurredAt.ToUnixTimeSeconds()),
                AppId = Application.IntegrationEvents.IntegrationEventEnvelope.SourceName,
                Headers = TraceHeaders(),
            };

            // With confirmation tracking enabled this awaits the broker ack and throws on nack.
            await channel.BasicPublishAsync(
                _settings.Exchange,
                message.RoutingKey,
                mandatory: false,
                properties,
                Encoding.UTF8.GetBytes(message.Payload),
                cancellationToken);
        }
        catch
        {
            // Start clean on the next attempt instead of reusing a broken channel.
            await ResetAsync();
            throw;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ResetAsync();
        _lock.Dispose();
    }

    /// <summary>W3C trace context (traceparent, tracestate) of the current publish, for the consumers.</summary>
    private static Dictionary<string, object?>? TraceHeaders()
    {
        if (Activity.Current is not { } activity)
        {
            return null;
        }

        var headers = new Dictionary<string, object?>();
        DistributedContextPropagator.Current.Inject(activity, headers, static (carrier, key, value) =>
        {
            if (carrier is Dictionary<string, object?> map && value is not null)
            {
                map[key] = value;
            }
        });
        return headers;
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        await ResetAsync();
        var factory = new ConnectionFactory
        {
            HostName = _settings.HostName,
            Port = _settings.Port,
            UserName = _settings.UserName,
            Password = _settings.Password,
            VirtualHost = _settings.VirtualHost,
            ClientProvidedName = "health-authorizations-api",
            AutomaticRecoveryEnabled = true,
        };

        _connection = await factory.CreateConnectionAsync(cancellationToken);
        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        await _channel.ExchangeDeclareAsync(
            _settings.Exchange,
            ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        return _channel;
    }

    private async Task ResetAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }
}
