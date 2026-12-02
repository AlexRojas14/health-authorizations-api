using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Application.Common.Concurrency;
using HealthAuthorizations.Application.Common.Exceptions;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Catalogs;
using HealthAuthorizations.Domain.CostSharing;
using HealthAuthorizations.Domain.ValueObjects;
using HealthAuthorizations.Infrastructure.Persistence.Converters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options), IApplicationDbContext
{
    public const string AuthorizationIdSequence = "AuthorizationIds";

    public DbSet<Authorization> Authorizations => Set<Authorization>();

    public DbSet<Affiliate> Affiliates => Set<Affiliate>();

    public DbSet<Policyholder> Policyholders => Set<Policyholder>();

    public DbSet<Intermediary> Intermediaries => Set<Intermediary>();

    public DbSet<Provider> Providers => Set<Provider>();

    public DbSet<ProviderType> ProviderTypes => Set<ProviderType>();

    public DbSet<ServiceType> ServiceTypes => Set<ServiceType>();

    public DbSet<CostSharingPolicy> CostSharingPolicies => Set<CostSharingPolicy>();

    public byte[] GetConcurrencyToken(object entity) =>
        Entry(entity).Property(ConcurrencyToken.PropertyName).OriginalValue as byte[] ?? [];

    /// <summary>Translates provider errors into application exceptions so the use cases stay database-agnostic.</summary>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 } sqlException)
        {
            throw new UniqueConstraintViolationException(sqlException.Message, ex);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>(AuthorizationIdSequence).StartsAt(1).IncrementsBy(1).HasMin(1);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

    /// <summary>Type-wide mappings so each configuration does not repeat them.</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Money>().HaveConversion<MoneyConverter>().HavePrecision(18, 2);
        configurationBuilder.Properties<Percentage>().HaveConversion<PercentageConverter>().HavePrecision(5, 2);
        configurationBuilder.Properties<AuthorizationStatus>().HaveConversion<byte>();
    }
}
