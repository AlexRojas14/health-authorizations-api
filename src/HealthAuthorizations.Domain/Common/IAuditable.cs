namespace HealthAuthorizations.Domain.Common;

/// <summary>
/// Entities whose audit trail (who and when) is filled in automatically
/// by the infrastructure when they are persisted.
/// </summary>
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; }

    string CreatedBy { get; }

    DateTimeOffset? ModifiedAt { get; }

    string? ModifiedBy { get; }
}
