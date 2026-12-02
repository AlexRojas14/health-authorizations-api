using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HealthAuthorizations.Infrastructure.Messaging.Outbox;

/// <summary>
/// Event waiting to be published. It is saved in the same transaction as the change
/// that caused it (transactional outbox), so an event is never lost nor published for a
/// change that was rolled back, even if RabbitMQ is down at that moment.
/// </summary>
internal sealed class OutboxMessage
{
    public Guid Id { get; init; }

    /// <summary>Routing key, for example <c>authorization.created.v1</c>.</summary>
    public string RoutingKey { get; init; } = string.Empty;

    /// <summary>Serialized <c>IntegrationEventEnvelope</c>.</summary>
    public string Payload { get; init; } = string.Empty;

    public DateTimeOffset OccurredAt { get; init; }

    public string? CorrelationId { get; init; }

    /// <summary>W3C trace context of the request that caused it, so the publish continues the same trace.</summary>
    public string? TraceParent { get; init; }

    public int Attempts { get; set; }

    public DateTimeOffset NextAttemptAt { get; set; }

    /// <summary>Lease taken by the instance publishing it, so two instances never publish the same batch.</summary>
    public DateTimeOffset? LockedUntil { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public string? LastError { get; set; }
}

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public const string TableName = "OutboxMessages";

    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable(TableName);
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.RoutingKey).HasMaxLength(150).IsUnicode(false);
        builder.Property(m => m.CorrelationId).HasMaxLength(64).IsUnicode(false);
        builder.Property(m => m.TraceParent).HasMaxLength(64).IsUnicode(false);
        builder.Property(m => m.LastError).HasMaxLength(1000);

        // Only pending messages are indexed: the table can grow without slowing down the processor.
        builder.HasIndex(m => new { m.NextAttemptAt, m.OccurredAt })
            .HasDatabaseName("IX_OutboxMessages_Pending")
            .HasFilter("[ProcessedAt] IS NULL");
    }
}
