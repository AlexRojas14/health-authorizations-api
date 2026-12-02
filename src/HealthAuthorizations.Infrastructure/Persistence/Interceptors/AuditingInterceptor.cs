using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HealthAuthorizations.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Fills the audit columns of <see cref="IAuditable"/> entities. It also marks an
/// authorization as modified when only its details changed, so the row version is
/// bumped and concurrent edits are still detected.
/// </summary>
internal sealed class AuditingInterceptor(ICurrentUser currentUser, TimeProvider timeProvider) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Apply(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Apply(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void TouchAuthorizationsWithChangedDetails(DbContext context)
    {
        var changedAuthorizationIds = context.ChangeTracker.Entries<AuthorizationDetail>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => (long)e.Property(nameof(AuthorizationDetail.AuthorizationId)).OriginalValue!)
            .ToHashSet();

        foreach (var entry in context.ChangeTracker.Entries<Authorization>())
        {
            if (entry.State == EntityState.Unchanged && changedAuthorizationIds.Contains(entry.Entity.Id))
            {
                entry.State = EntityState.Modified;
            }
        }
    }

    private void Apply(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        TouchAuthorizationsWithChangedDetails(context);

        var now = timeProvider.GetUtcNow();
        var user = currentUser.UserName;

        foreach (var entry in context.ChangeTracker.Entries<IAuditable>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(nameof(IAuditable.CreatedAt)).CurrentValue = now;
                    entry.Property(nameof(IAuditable.CreatedBy)).CurrentValue = user;
                    break;
                case EntityState.Modified:
                    entry.Property(nameof(IAuditable.ModifiedAt)).CurrentValue = now;
                    entry.Property(nameof(IAuditable.ModifiedBy)).CurrentValue = user;
                    break;
            }
        }
    }
}
