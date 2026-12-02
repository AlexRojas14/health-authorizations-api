using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Catalogs;
using HealthAuthorizations.Domain.CostSharing;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.Application.Abstractions;

/// <summary>
/// Unit of work used by the use cases. Exposing <see cref="DbSet{TEntity}"/>
/// avoids a generic repository layer that would only wrap EF Core, while the
/// SQL Server specifics stay in the infrastructure.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Authorization> Authorizations { get; }

    DbSet<Affiliate> Affiliates { get; }

    DbSet<Policyholder> Policyholders { get; }

    DbSet<Intermediary> Intermediaries { get; }

    DbSet<Provider> Providers { get; }

    DbSet<ProviderType> ProviderTypes { get; }

    DbSet<ServiceType> ServiceTypes { get; }

    DbSet<CostSharingPolicy> CostSharingPolicies { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
