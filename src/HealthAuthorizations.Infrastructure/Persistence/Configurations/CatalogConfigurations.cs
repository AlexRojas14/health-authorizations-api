using HealthAuthorizations.Domain.Catalogs;
using HealthAuthorizations.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HealthAuthorizations.Infrastructure.Persistence.Configurations;

internal static class CatalogEntityConfiguration
{
    /// <summary>Mapping shared by every catalog identified by a unique code.</summary>
    public static void ConfigureCatalog<TCatalog>(this EntityTypeBuilder<TCatalog> builder, string table)
        where TCatalog : CatalogEntity
    {
        builder.ToTable(table);
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Code).HasMaxLength(20).IsUnicode(false);
        builder.Property(c => c.Name).HasMaxLength(150);
        builder.HasIndex(c => c.Code).IsUnique();
    }
}

internal sealed class ServiceTypeConfiguration : IEntityTypeConfiguration<ServiceType>
{
    public void Configure(EntityTypeBuilder<ServiceType> builder)
    {
        builder.ConfigureCatalog("ServiceTypes");
        builder.HasData(SeedData.ServiceTypes);
    }
}

internal sealed class ProviderTypeConfiguration : IEntityTypeConfiguration<ProviderType>
{
    public void Configure(EntityTypeBuilder<ProviderType> builder)
    {
        builder.ConfigureCatalog("ProviderTypes");

        // Which service types each provider type may authorize.
        builder.HasMany(p => p.AllowedServices)
            .WithMany()
            .UsingEntity(
                "ProviderTypeServiceTypes",
                right => right.HasOne(typeof(ServiceType)).WithMany().HasForeignKey("ServiceTypeId").OnDelete(DeleteBehavior.Restrict),
                left => left.HasOne(typeof(ProviderType)).WithMany().HasForeignKey("ProviderTypeId").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.HasKey("ProviderTypeId", "ServiceTypeId");
                    join.HasData(SeedData.ProviderTypeServiceTypes);
                });
        builder.Navigation(p => p.AllowedServices).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasData(SeedData.ProviderTypes);
    }
}

internal sealed class ProviderConfiguration : IEntityTypeConfiguration<Provider>
{
    public void Configure(EntityTypeBuilder<Provider> builder)
    {
        builder.ConfigureCatalog("Providers");
        builder.HasOne(p => p.ProviderType)
            .WithMany()
            .HasForeignKey(p => p.ProviderTypeId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasData(SeedData.Providers);
    }
}

internal sealed class IntermediaryConfiguration : IEntityTypeConfiguration<Intermediary>
{
    public void Configure(EntityTypeBuilder<Intermediary> builder)
    {
        builder.ConfigureCatalog("Intermediaries");
        builder.Property(i => i.DocumentNumber).HasMaxLength(20).IsUnicode(false);
        builder.HasIndex(i => i.DocumentNumber).IsUnique();
        builder.HasData(SeedData.Intermediaries);
    }
}

internal sealed class PolicyholderConfiguration : IEntityTypeConfiguration<Policyholder>
{
    public void Configure(EntityTypeBuilder<Policyholder> builder)
    {
        builder.ConfigureCatalog("Policyholders");
        builder.Property(p => p.TaxId).HasMaxLength(20).IsUnicode(false);
        builder.HasIndex(p => p.TaxId).IsUnique();
        builder.HasOne(p => p.Intermediary)
            .WithMany()
            .HasForeignKey(p => p.IntermediaryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasData(SeedData.Policyholders);
    }
}

internal sealed class AffiliateConfiguration : IEntityTypeConfiguration<Affiliate>
{
    public void Configure(EntityTypeBuilder<Affiliate> builder)
    {
        builder.ToTable("Affiliates");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.AffiliateNumber).HasMaxLength(20).IsUnicode(false);
        builder.Property(a => a.DocumentNumber).HasMaxLength(20).IsUnicode(false);
        builder.Property(a => a.FirstName).HasMaxLength(100);
        builder.Property(a => a.LastName).HasMaxLength(100);
        builder.HasIndex(a => a.AffiliateNumber).IsUnique();
        builder.HasIndex(a => a.DocumentNumber).IsUnique();
        builder.HasOne(a => a.Policyholder)
            .WithMany()
            .HasForeignKey(a => a.PolicyholderId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasData(SeedData.Affiliates);
    }
}
