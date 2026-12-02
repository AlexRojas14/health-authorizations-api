using HealthAuthorizations.Application.Common.Concurrency;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Catalogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HealthAuthorizations.Infrastructure.Persistence.Configurations;

internal sealed class AuthorizationConfiguration : IEntityTypeConfiguration<Authorization>
{
    public void Configure(EntityTypeBuilder<Authorization> builder)
    {
        builder.ToTable("Authorizations", table =>
        {
            table.HasCheckConstraint("CK_Authorizations_Status", "[Status] IN (1, 2)");
            table.HasCheckConstraint(
                "CK_Authorizations_Amounts",
                "[TotalClaimedAmount] >= 0 AND [TotalInsurerAmount] >= 0 AND [TotalAffiliateAmount] >= 0 " +
                "AND [TotalInsurerAmount] + [TotalAffiliateAmount] = [TotalClaimedAmount]");
            table.HasCheckConstraint(
                "CK_Authorizations_Deactivation",
                "[Status] <> 2 OR ([DeactivationReason] IS NOT NULL AND [DeactivatedAt] IS NOT NULL)");
        });

        // The id comes from the AuthorizationIds sequence before inserting.
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Number).HasMaxLength(20).IsUnicode(false);
        builder.Property(a => a.Diagnosis).HasMaxLength(500);
        builder.Property(a => a.Notes).HasMaxLength(1000);
        builder.Property(a => a.DeactivationReason).HasMaxLength(500);
        builder.Property(a => a.IdempotencyKey).HasMaxLength(100).IsUnicode(false);
        builder.Property(a => a.CreatedBy).HasMaxLength(100);
        builder.Property(a => a.ModifiedBy).HasMaxLength(100);

        // Optimistic concurrency: exposed to clients as the ETag.
        builder.Property<byte[]>(ConcurrencyToken.PropertyName).IsRowVersion();

        builder.Ignore(a => a.DomainEvents);

        builder.HasMany(a => a.Details)
            .WithOne()
            .HasForeignKey(d => d.AuthorizationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(a => a.Details).UsePropertyAccessMode(PropertyAccessMode.Field);

        // References without navigations: the aggregate only keeps the ids.
        builder.HasOne<Affiliate>().WithMany().HasForeignKey(a => a.AffiliateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Provider>().WithMany().HasForeignKey(a => a.ProviderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Policyholder>().WithMany().HasForeignKey(a => a.PolicyholderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Intermediary>().WithMany().HasForeignKey(a => a.IntermediaryId).OnDelete(DeleteBehavior.Restrict);

        ConfigureIndexes(builder);
    }

    /// <summary>
    /// Indexes designed for keyset pagination ordered by (AuthorizationDate DESC, Id DESC),
    /// optionally filtered by the most common search criteria.
    /// </summary>
    private static void ConfigureIndexes(EntityTypeBuilder<Authorization> builder)
    {
        builder.HasIndex(a => a.Number).IsUnique();

        builder.HasIndex(a => a.IdempotencyKey)
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL");

        // Covering index for the default listing: no key lookups for a page of results.
        builder.HasIndex(a => new { a.AuthorizationDate, a.Id })
            .IsDescending(true, true)
            .HasDatabaseName("IX_Authorizations_AuthorizationDate_Id")
            .IncludeProperties(a => new
            {
                a.Number,
                a.AffiliateId,
                a.ProviderId,
                a.PolicyholderId,
                a.Status,
                a.TotalClaimedAmount,
                a.TotalInsurerAmount,
                a.TotalAffiliateAmount,
            });

        builder.HasIndex(a => new { a.AffiliateId, a.AuthorizationDate, a.Id }).IsDescending(false, true, true);
        builder.HasIndex(a => new { a.ProviderId, a.AuthorizationDate, a.Id }).IsDescending(false, true, true);
        builder.HasIndex(a => new { a.PolicyholderId, a.AuthorizationDate, a.Id }).IsDescending(false, true, true);
        builder.HasIndex(a => new { a.IntermediaryId, a.AuthorizationDate, a.Id }).IsDescending(false, true, true);
        builder.HasIndex(a => new { a.Status, a.AuthorizationDate, a.Id }).IsDescending(false, true, true);
    }
}
