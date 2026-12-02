namespace HealthAuthorizations.Domain.Common;

/// <summary>Object with its own identity.</summary>
public abstract class Entity<TId>
    where TId : notnull
{
    protected Entity()
    {
        Id = default!;
    }

    protected Entity(TId id)
    {
        Id = id;
    }

    public TId Id { get; protected set; }
}
