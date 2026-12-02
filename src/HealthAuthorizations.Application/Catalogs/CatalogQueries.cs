using AutoMapper;
using AutoMapper.QueryableExtensions;
using FluentValidation;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Application.Common.Pagination;
using HealthAuthorizations.Domain.Catalogs;
using HealthAuthorizations.Domain.CostSharing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.Application.Catalogs;

public enum CatalogType
{
    ServiceTypes = 1,
    ProviderTypes = 2,
    Intermediaries = 3,
    Policyholders = 4,
}

public sealed record CatalogItemDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public bool IsActive { get; init; }
}

public sealed record ProviderDto
{
    public int Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public int ProviderTypeId { get; init; }

    public string ProviderTypeName { get; init; } = string.Empty;

    public bool IsActive { get; init; }
}

public sealed record AffiliateDto
{
    public int Id { get; init; }

    public string AffiliateNumber { get; init; } = string.Empty;

    public string DocumentNumber { get; init; } = string.Empty;

    public string FullName { get; init; } = string.Empty;

    public DateOnly BirthDate { get; init; }

    public int PolicyholderId { get; init; }

    public string PolicyholderName { get; init; } = string.Empty;

    public int? IntermediaryId { get; init; }

    public string? IntermediaryName { get; init; }

    public bool IsActive { get; init; }
}

public sealed record CostSharingPolicyDto
{
    public int Id { get; init; }

    public int? ServiceTypeId { get; init; }

    public decimal InsurerPercentage { get; init; }

    public decimal AffiliatePercentage { get; init; }

    public DateOnly ValidFrom { get; init; }

    public DateOnly? ValidTo { get; init; }
}

/// <summary>Small catalogs returned complete, ordered by name.</summary>
public sealed record GetCatalogQuery(CatalogType Type, bool OnlyActive = false) : IRequest<IReadOnlyList<CatalogItemDto>>;

public sealed record GetProvidersQuery(int? ProviderTypeId = null, bool OnlyActive = false)
    : IRequest<IReadOnlyList<ProviderDto>>;

/// <summary>Affiliates can be many, so they are searched and paginated.</summary>
public sealed record SearchAffiliatesQuery : IRequest<PagedList<AffiliateDto>>
{
    public const int MaxPageSize = 100;

    /// <summary>Matches the start of the affiliate number, the document or the last name.</summary>
    public string? Search { get; init; }

    public int? PolicyholderId { get; init; }

    public bool OnlyActive { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}

/// <summary>Cost sharing rules in force and historical, so clients can see how amounts are split.</summary>
public sealed record GetCostSharingPoliciesQuery : IRequest<IReadOnlyList<CostSharingPolicyDto>>;

internal sealed class GetCatalogValidator : AbstractValidator<GetCatalogQuery>
{
    public GetCatalogValidator() => RuleFor(x => x.Type).IsInEnum().WithName("catálogo");
}

internal sealed class SearchAffiliatesValidator : AbstractValidator<SearchAffiliatesQuery>
{
    public SearchAffiliatesValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithName("página");
        RuleFor(x => x.PageSize).InclusiveBetween(1, SearchAffiliatesQuery.MaxPageSize).WithName("tamaño de página");
        RuleFor(x => x.Search).MaximumLength(100).WithName("búsqueda");
    }
}

internal sealed class CatalogQueryHandlers(IApplicationDbContext db, IMapper mapper)
    : IRequestHandler<GetCatalogQuery, IReadOnlyList<CatalogItemDto>>,
      IRequestHandler<GetProvidersQuery, IReadOnlyList<ProviderDto>>,
      IRequestHandler<SearchAffiliatesQuery, PagedList<AffiliateDto>>,
      IRequestHandler<GetCostSharingPoliciesQuery, IReadOnlyList<CostSharingPolicyDto>>
{
    public async Task<IReadOnlyList<CatalogItemDto>> Handle(GetCatalogQuery request, CancellationToken cancellationToken) =>
        request.Type switch
        {
            CatalogType.ServiceTypes => await ListAsync(db.ServiceTypes, request.OnlyActive, cancellationToken),
            CatalogType.ProviderTypes => await ListAsync(db.ProviderTypes, request.OnlyActive, cancellationToken),
            CatalogType.Intermediaries => await ListAsync(db.Intermediaries, request.OnlyActive, cancellationToken),
            CatalogType.Policyholders => await ListAsync(db.Policyholders, request.OnlyActive, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Type, "Unknown catalog."),
        };

    public async Task<IReadOnlyList<ProviderDto>> Handle(GetProvidersQuery request, CancellationToken cancellationToken)
    {
        var providers = db.Providers.AsNoTracking();
        if (request.ProviderTypeId is { } providerTypeId)
        {
            providers = providers.Where(p => p.ProviderTypeId == providerTypeId);
        }

        if (request.OnlyActive)
        {
            providers = providers.Where(p => p.IsActive);
        }

        return await providers
            .OrderBy(p => p.Name)
            .ProjectTo<ProviderDto>(mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);
    }

    public async Task<PagedList<AffiliateDto>> Handle(SearchAffiliatesQuery request, CancellationToken cancellationToken)
    {
        var affiliates = db.Affiliates.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim();
            affiliates = affiliates.Where(a =>
                a.AffiliateNumber.StartsWith(term)
                || a.DocumentNumber.StartsWith(term)
                || a.LastName.StartsWith(term));
        }

        if (request.PolicyholderId is { } policyholderId)
        {
            affiliates = affiliates.Where(a => a.PolicyholderId == policyholderId);
        }

        if (request.OnlyActive)
        {
            affiliates = affiliates.Where(a => a.IsActive);
        }

        var total = await affiliates.CountAsync(cancellationToken);
        var items = await affiliates
            .OrderBy(a => a.LastName)
            .ThenBy(a => a.FirstName)
            .ThenBy(a => a.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ProjectTo<AffiliateDto>(mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        return new PagedList<AffiliateDto>(items, request.Page, request.PageSize, total);
    }

    public async Task<IReadOnlyList<CostSharingPolicyDto>> Handle(
        GetCostSharingPoliciesQuery request,
        CancellationToken cancellationToken)
    {
        var policies = await db.CostSharingPolicies
            .AsNoTracking()
            .OrderBy(p => p.ServiceTypeId)
            .ThenByDescending(p => p.ValidFrom)
            .ToListAsync(cancellationToken);

        return mapper.Map<List<CostSharingPolicyDto>>(policies);
    }

    private async Task<IReadOnlyList<CatalogItemDto>> ListAsync<T>(
        IQueryable<T> catalog,
        bool onlyActive,
        CancellationToken cancellationToken)
        where T : CatalogEntity
    {
        var query = catalog.AsNoTracking();
        if (onlyActive)
        {
            query = query.Where(c => c.IsActive);
        }

        return await query
            .OrderBy(c => c.Name)
            .ProjectTo<CatalogItemDto>(mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);
    }
}

internal sealed class CatalogProfile : Profile
{
    public CatalogProfile()
    {
        CreateMap<ServiceType, CatalogItemDto>();
        CreateMap<ProviderType, CatalogItemDto>();
        CreateMap<Intermediary, CatalogItemDto>();
        CreateMap<Policyholder, CatalogItemDto>();

        CreateMap<Provider, ProviderDto>()
            .ForMember(d => d.ProviderTypeName, o => o.MapFrom(s => s.ProviderType!.Name));

        CreateMap<Affiliate, AffiliateDto>()
            .ForMember(d => d.FullName, o => o.MapFrom(s => s.FirstName + " " + s.LastName))
            .ForMember(d => d.PolicyholderName, o => o.MapFrom(s => s.Policyholder!.Name))
            .ForMember(d => d.IntermediaryId, o => o.MapFrom(s => s.Policyholder!.IntermediaryId))
            .ForMember(d => d.IntermediaryName, o => o.MapFrom(s => s.Policyholder!.Intermediary!.Name));

        CreateMap<CostSharingPolicy, CostSharingPolicyDto>();
    }
}
