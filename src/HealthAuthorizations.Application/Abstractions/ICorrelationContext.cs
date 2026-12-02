namespace HealthAuthorizations.Application.Abstractions;

/// <summary>Correlation id of the current operation, propagated to the published events.</summary>
public interface ICorrelationContext
{
    string? CorrelationId { get; }
}
