using System.ComponentModel.DataAnnotations;

namespace HealthAuthorizations.Infrastructure.Messaging;

/// <summary>Event publishing settings (<c>Messaging</c> section).</summary>
public sealed class MessagingOptions
{
    public const string SectionName = "Messaging";

    /// <summary>
    /// When disabled, events still accumulate in the outbox and are published as soon as it
    /// is enabled again: turning RabbitMQ off never loses events.
    /// </summary>
    public bool Enabled { get; init; }

    [Range(1, 3600)]
    public int PollingIntervalSeconds { get; init; } = 2;

    [Range(1, 1000)]
    public int BatchSize { get; init; } = 50;

    /// <summary>Upper bound of the exponential backoff between failed attempts.</summary>
    [Range(1, 86400)]
    public int MaxRetryDelaySeconds { get; init; } = 300;

    [Required]
    public RabbitMqOptions RabbitMq { get; init; } = new();
}

public sealed class RabbitMqOptions
{
    [Required]
    public string HostName { get; init; } = "localhost";

    [Range(1, 65535)]
    public int Port { get; init; } = 5672;

    [Required]
    public string UserName { get; init; } = "guest";

    /// <summary>Secret: user-secrets in development, a Kubernetes secret in the cluster.</summary>
    public string Password { get; init; } = string.Empty;

    public string VirtualHost { get; init; } = "/";

    /// <summary>Topic exchange where every event is published.</summary>
    [Required]
    public string Exchange { get; init; } = "health-authorizations.events";
}
