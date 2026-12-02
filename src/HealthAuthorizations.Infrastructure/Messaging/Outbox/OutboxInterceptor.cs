using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Application.IntegrationEvents;
using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.Infrastructure.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HealthAuthorizations.Infrastructure.Messaging.Outbox;

/// <summary>
/// Turns the domain events of the aggregates being saved into outbox messages that are
/// inserted by the same <c>SaveChanges</c>: the change and its events commit or fail together.
/// </summary>
internal sealed class OutboxInterceptor(ICorrelationContext correlation, TimeProvider timeProvider, OutboxMetrics metrics) : SaveChangesInterceptor
{
    public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    // Events counted only once the transaction that stores them has committed.
    private readonly List<string> _pending = [];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        AddOutboxMessages(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        AddOutboxMessages(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        RecordPending();
        return base.SavedChanges(eventData, result);
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        RecordPending();
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        _pending.Clear();
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pending.Clear();
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void RecordPending()
    {
        foreach (var routingKey in _pending)
        {
            metrics.Recorded(routingKey);
        }

        _pending.Clear();
    }

    private void AddOutboxMessages(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var aggregates = context.ChangeTracker.Entries<IHasDomainEvents>()
            .Select(entry => entry.Entity)
            .Where(entity => entity.DomainEvents.Count > 0)
            .ToList();

        var now = timeProvider.GetUtcNow();
        foreach (var aggregate in aggregates)
        {
            foreach (var domainEvent in aggregate.DomainEvents)
            {
                if (IntegrationEventMapper.Map(domainEvent, correlation.CorrelationId) is not { } envelope)
                {
                    continue;
                }

                context.Set<OutboxMessage>().Add(new OutboxMessage
                {
                    Id = envelope.Id,
                    RoutingKey = envelope.RoutingKey,
                    Payload = JsonSerializer.Serialize(envelope, SerializerOptions),
                    OccurredAt = envelope.OccurredAt,
                    CorrelationId = envelope.CorrelationId,
                    TraceParent = Activity.Current?.Id,
                    NextAttemptAt = now,
                });
                _pending.Add(envelope.RoutingKey);
            }

            aggregate.ClearDomainEvents();
        }
    }
}
