using HealthAuthorizations.Domain.Catalogs;
using HealthAuthorizations.Domain.CostSharing;
using HealthAuthorizations.Infrastructure.Persistence.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HealthAuthorizations.Infrastructure.Persistence.Configurations;

internal sealed class CostSharingPolicyConfiguration : IEntityTypeConfiguration<CostSharingPolicy>
{
    public void Configure(EntityTypeBuilder<CostSharingPolicy> builder)
    {
        builder.ToTable("CostSharingPolicies", table =>
        {
            table.HasCheckConstraint("CK_CostSharingPolicies_InsurerPercentage", "[InsurerPercentage] BETWEEN 0 AND 100");
            table.HasCheckConstraint("CK_CostSharingPolicies_Validity", "[ValidTo] IS NULL OR [ValidTo] >= [ValidFrom]");
        });

        builder.HasKey(p => p.Id);

        builder.HasOne<ServiceType>()
            .WithMany()
            .HasForeignKey(p => p.ServiceTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.ServiceTypeId, p.ValidFrom });

        builder.HasData(SeedData.CostSharingPolicies);
    }
}
