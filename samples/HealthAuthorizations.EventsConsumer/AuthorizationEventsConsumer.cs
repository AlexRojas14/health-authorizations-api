using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace HealthAuthorizations.EventsConsumer;

/// <summary>
/// Sample subscriber (for example an audit or notification service). It declares its own
/// durable queue bound to the events exchange, acknowledges manually after processing, skips
/// duplicates and sends messages it cannot process to a dead-letter queue for inspection.
/// </summary>
internal sealed partial class AuthorizationEventsConsumer(
    IOptions<ConsumerOptions> options,
    ProcessedMessages processed,
    ILogger<AuthorizationEventsConsumer> logger) : BackgroundService
{
    private readonly ConsumerOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.HostName,
            Port = _options.Port,
            UserName = _options.UserName,
            Password = _options.Password,
            VirtualHost = _options.VirtualHost,
            ClientProvidedName = "health-authorizations-events-consumer",
            AutomaticRecoveryEnabled = true,
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await DeclareTopologyAsync(channel, stoppingToken);
        await channel.BasicQosAsync(0, _options.PrefetchCount, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => HandleAsync(channel, delivery, stoppingToken);
        await channel.BasicConsumeAsync(_options.Queue, autoAck: false, consumer, stoppingToken);

        LogListening(_options.Queue, _options.BindingKey);
        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    private async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        var deadLetterExchange = $"{_options.Queue}.dlx";
        var deadLetterQueue = $"{_options.Queue}.dlq";

        await channel.ExchangeDeclareAsync(_options.Exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(deadLetterExchange, ExchangeType.Fanout, durable: true, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(deadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(deadLetterQueue, deadLetterExchange, string.Empty, cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            _options.Queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-dead-letter-exchange"] = deadLetterExchange },
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(_options.Queue, _options.Exchange, _options.BindingKey, cancellationToken: cancellationToken);
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        var messageId = delivery.BasicProperties.MessageId ?? string.Empty;
        try
        {
            if (!processed.TryAdd(messageId))
            {
                LogDuplicate(messageId);
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
                return;
            }

            using var document = JsonDocument.Parse(Encoding.UTF8.GetString(delivery.Body.Span));
            var data = document.RootElement.GetProperty("data");
            var number = data.TryGetProperty("number", out var value) ? value.GetString() : null;

            LogReceived(delivery.RoutingKey, messageId, number, delivery.BasicProperties.CorrelationId);
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // A malformed message will never succeed: park it in the dead-letter queue.
            LogRejected(ex, messageId);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Listening on queue {Queue} bound to {BindingKey}")]
    private partial void LogListening(string queue, string bindingKey);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Received {RoutingKey} {MessageId} for authorization {Number} (correlation {CorrelationId})")]
    private partial void LogReceived(string routingKey, string messageId, string? number, string? correlationId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Skipped duplicate message {MessageId}")]
    private partial void LogDuplicate(string messageId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Message {MessageId} sent to the dead-letter queue")]
    private partial void LogRejected(Exception exception, string messageId);
}
