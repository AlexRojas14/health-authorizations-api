namespace HealthAuthorizations.Application.Abstractions;

/// <summary>
/// Reserves the next authorization id before persisting, so the aggregate can
/// build its number and domain events with the final id.
/// </summary>
public interface IAuthorizationIdGenerator
{
    Task<long> NextIdAsync(CancellationToken cancellationToken = default);
}
