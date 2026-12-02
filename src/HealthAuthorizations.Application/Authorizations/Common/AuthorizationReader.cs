using AutoMapper;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Application.Common.Concurrency;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.Application.Authorizations.Common;

/// <summary>
/// Read model of a single authorization, resolved with one SQL query (names
/// included). Used by the detail query and as the response of every command.
/// </summary>
internal sealed class AuthorizationReader(IApplicationDbContext db, IMapper mapper)
{
    public async Task<AuthorizationDetailDto?> FindAsync(long id, CancellationToken cancellationToken)
    {
        var row = await (
                from a in db.Authorizations.AsNoTracking()
                join affiliate in db.Affiliates on a.AffiliateId equals affiliate.Id
                join provider in db.Providers on a.ProviderId equals provider.Id
                join policyholder in db.Policyholders on a.PolicyholderId equals policyholder.Id
                where a.Id == id
                select new AuthorizationRow
                {
                    Id = a.Id,
                    Number = a.Number,
                    Status = a.Status,
                    AuthorizationDate = a.AuthorizationDate,
                    AffiliateId = a.AffiliateId,
                    AffiliateName = affiliate.FirstName + " " + affiliate.LastName,
                    ProviderId = a.ProviderId,
                    ProviderName = provider.Name,
                    PolicyholderId = a.PolicyholderId,
                    PolicyholderName = policyholder.Name,
                    IntermediaryId = a.IntermediaryId,
                    IntermediaryName = db.Intermediaries
                        .Where(i => i.Id == a.IntermediaryId)
                        .Select(i => i.Name)
                        .FirstOrDefault(),
                    Diagnosis = a.Diagnosis,
                    Notes = a.Notes,
                    TotalClaimedAmount = a.TotalClaimedAmount,
                    TotalInsurerAmount = a.TotalInsurerAmount,
                    TotalAffiliateAmount = a.TotalAffiliateAmount,
                    DeactivationReason = a.DeactivationReason,
                    DeactivatedAt = a.DeactivatedAt,
                    CreatedAt = a.CreatedAt,
                    CreatedBy = a.CreatedBy,
                    ModifiedAt = a.ModifiedAt,
                    ModifiedBy = a.ModifiedBy,
                    Version = EF.Property<byte[]>(a, ConcurrencyToken.PropertyName),
                    Services = a.Details
                        .OrderBy(d => d.Id)
                        .Select(d => new AuthorizationServiceRow
                        {
                            Id = d.Id,
                            ServiceTypeId = d.ServiceTypeId,
                            ServiceTypeName = db.ServiceTypes
                                .Where(t => t.Id == d.ServiceTypeId)
                                .Select(t => t.Name)
                                .First(),
                            Description = d.Description,
                            ClaimedAmount = d.ClaimedAmount,
                            InsurerPercentage = d.InsurerPercentage,
                            InsurerAmount = d.InsurerAmount,
                            AffiliateAmount = d.AffiliateAmount,
                        })
                        .ToList(),
                })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : mapper.Map<AuthorizationDetailDto>(row);
    }
}

/// <summary>
/// Raw projection. Value objects are materialized by EF Core (their <c>.Value</c>
/// cannot be translated to SQL) and converted to numbers by AutoMapper.
/// </summary>
internal sealed class AuthorizationRow
{
    public long Id { get; init; }

    public string Number { get; init; } = string.Empty;

    public AuthorizationStatus Status { get; init; }

    public DateOnly AuthorizationDate { get; init; }

    public int AffiliateId { get; init; }

    public string AffiliateName { get; init; } = string.Empty;

    public int ProviderId { get; init; }

    public string ProviderName { get; init; } = string.Empty;

    public int PolicyholderId { get; init; }

    public string PolicyholderName { get; init; } = string.Empty;

    public int? IntermediaryId { get; init; }

    public string? IntermediaryName { get; init; }

    public string? Diagnosis { get; init; }

    public string? Notes { get; init; }

    public Money TotalClaimedAmount { get; init; }

    public Money TotalInsurerAmount { get; init; }

    public Money TotalAffiliateAmount { get; init; }

    public string? DeactivationReason { get; init; }

    public DateTimeOffset? DeactivatedAt { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public string CreatedBy { get; init; } = string.Empty;

    public DateTimeOffset? ModifiedAt { get; init; }

    public string? ModifiedBy { get; init; }

    public byte[] Version { get; init; } = [];

    public List<AuthorizationServiceRow> Services { get; init; } = [];
}

internal sealed class AuthorizationServiceRow
{
    public long Id { get; init; }

    public int ServiceTypeId { get; init; }

    public string ServiceTypeName { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public Money ClaimedAmount { get; init; }

    public Percentage InsurerPercentage { get; init; }

    public Money InsurerAmount { get; init; }

    public Money AffiliateAmount { get; init; }
}

internal sealed class AuthorizationProfile : Profile
{
    public AuthorizationProfile()
    {
        CreateMap<AuthorizationServiceInput, RequestedService>();

        CreateMap<AuthorizationServiceRow, AuthorizationServiceDto>();

        CreateMap<AuthorizationRow, AuthorizationDetailDto>()
            .ForMember(d => d.Affiliate, o => o.MapFrom(s => new EntityReferenceDto(s.AffiliateId, s.AffiliateName)))
            .ForMember(d => d.Provider, o => o.MapFrom(s => new EntityReferenceDto(s.ProviderId, s.ProviderName)))
            .ForMember(d => d.Policyholder, o => o.MapFrom(s => new EntityReferenceDto(s.PolicyholderId, s.PolicyholderName)))
            .ForMember(d => d.Intermediary, o => o.MapFrom(s => s.IntermediaryId == null
                ? null
                : new EntityReferenceDto(s.IntermediaryId.Value, s.IntermediaryName ?? string.Empty)))
            .ForMember(d => d.Version, o => o.MapFrom(s => ConcurrencyToken.Encode(s.Version)));
    }
}
