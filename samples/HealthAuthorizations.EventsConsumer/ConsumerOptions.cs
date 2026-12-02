namespace HealthAuthorizations.EventsConsumer;

internal sealed class ConsumerOptions
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; init; } = "localhost";

    public int Port { get; init; } = 5672;

    public string UserName { get; init; } = "health";

    public string Password { get; init; } = string.Empty;

    public string VirtualHost { get; init; } = "/";

    public string Exchange { get; init; } = "health-authorizations.events";

    public string Queue { get; init; } = "health-authorizations.audit";

    /// <summary>Topic pattern: every authorization event of contract version 1.</summary>
    public string BindingKey { get; init; } = "authorization.*.v1";

    public ushort PrefetchCount { get; init; } = 10;
}
