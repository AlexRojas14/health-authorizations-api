using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Catalogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HealthAuthorizations.Infrastructure.Persistence.Configurations;

internal sealed class AuthorizationDetailConfiguration : IEntityTypeConfiguration<AuthorizationDetail>
{
    public void Configure(EntityTypeBuilder<AuthorizationDetail> builder)
    {
        builder.ToTable("AuthorizationDetails", table =>
        {
            table.HasCheckConstraint(
                "CK_AuthorizationDetails_Amounts",
                "[ClaimedAmount] > 0 AND [InsurerAmount] >= 0 AND [AffiliateAmount] >= 0 " +
                "AND [InsurerAmount] + [AffiliateAmount] = [ClaimedAmount]");
            table.HasCheckConstraint(
                "CK_AuthorizationDetails_InsurerPercentage",
                "[InsurerPercentage] BETWEEN 0 AND 100");
        });

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Description).HasMaxLength(300);

        builder.HasOne<ServiceType>()
            .WithMany()
            .HasForeignKey(d => d.ServiceTypeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
