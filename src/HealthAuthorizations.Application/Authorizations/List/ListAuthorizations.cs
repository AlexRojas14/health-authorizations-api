using AutoMapper;
using FluentValidation;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Common.Pagination;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.ValueObjects;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.Application.Authorizations.List;

/// <summary>
/// Authorization listing ordered from newest to oldest with keyset pagination:
/// each page is an index seek, so its cost does not grow with the page number.
/// </summary>
public sealed record ListAuthorizationsQuery : IRequest<CursorPage<AuthorizationSummaryDto>>
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public string? Number { get; init; }

    public int? AffiliateId { get; init; }

    public int? ProviderId { get; init; }

    public int? PolicyholderId { get; init; }

    public int? IntermediaryId { get; init; }

    public AuthorizationStatus? Status { get; init; }

    public DateOnly? DateFrom { get; init; }

    public DateOnly? DateTo { get; init; }

    /// <summary>Value of <c>NextCursor</c> from the previous page; empty for the first page.</summary>
    public string? Cursor { get; init; }

    public int PageSize { get; init; } = DefaultPageSize;
}

internal sealed class ListAuthorizationsValidator : AbstractValidator<ListAuthorizationsQuery>
{
    public ListAuthorizationsValidator()
    {
        RuleFor(x => x.PageSize).InclusiveBetween(1, ListAuthorizationsQuery.MaxPageSize).WithName("tamaño de página");
        RuleFor(x => x.Number).MaximumLength(20).WithName("número");
        RuleFor(x => x.Status).IsInEnum().WithName("estado");
        RuleFor(x => x.DateTo)
            .GreaterThanOrEqualTo(x => x.DateFrom)
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue)
            .WithMessage("La fecha final debe ser mayor o igual que la fecha inicial.");
        RuleFor(x => x.Cursor)
            .Must(cursor => KeysetCursor.TryDecode(cursor, out _))
            .When(x => !string.IsNullOrEmpty(x.Cursor))
            .WithMessage("El cursor de paginación no es válido.");
    }
}

internal sealed class ListAuthorizationsHandler(IApplicationDbContext db, IMapper mapper)
    : IRequestHandler<ListAuthorizationsQuery, CursorPage<AuthorizationSummaryDto>>
{
    public async Task<CursorPage<AuthorizationSummaryDto>> Handle(
        ListAuthorizationsQuery request,
        CancellationToken cancellationToken)
    {
        var authorizations = ApplyFilters(db.Authorizations.AsNoTracking(), request);

        if (KeysetCursor.TryDecode(request.Cursor, out var cursor) && cursor is not null)
        {
            authorizations = authorizations.Where(a =>
                a.AuthorizationDate < cursor.Date || (a.AuthorizationDate == cursor.Date && a.Id < cursor.Id));
        }

        // One extra row tells whether there is a next page without a COUNT(*).
        var rows = await (
                from a in authorizations
                    .OrderByDescending(a => a.AuthorizationDate)
                    .ThenByDescending(a => a.Id)
                    .Take(request.PageSize + 1)
                join affiliate in db.Affiliates on a.AffiliateId equals affiliate.Id
                join provider in db.Providers on a.ProviderId equals provider.Id
                join policyholder in db.Policyholders on a.PolicyholderId equals policyholder.Id
                orderby a.AuthorizationDate descending, a.Id descending
                select new AuthorizationSummaryRow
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
                    TotalClaimedAmount = a.TotalClaimedAmount,
                    TotalInsurerAmount = a.TotalInsurerAmount,
                    TotalAffiliateAmount = a.TotalAffiliateAmount,
                })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > request.PageSize;
        var page = hasMore ? rows.Take(request.PageSize).ToList() : rows;
        var nextCursor = hasMore ? new KeysetCursor(page[^1].AuthorizationDate, page[^1].Id).Encode() : null;

        return new CursorPage<AuthorizationSummaryDto>(
            mapper.Map<List<AuthorizationSummaryDto>>(page),
            request.PageSize,
            nextCursor);
    }

    private static IQueryable<Authorization> ApplyFilters(IQueryable<Authorization> query, ListAuthorizationsQuery request)
    {
        if (!string.IsNullOrWhiteSpace(request.Number))
        {
            var number = request.Number.Trim().ToUpperInvariant();
            query = query.Where(a => a.Number == number);
        }

        if (request.AffiliateId is { } affiliateId)
        {
            query = query.Where(a => a.AffiliateId == affiliateId);
        }

        if (request.ProviderId is { } providerId)
        {
            query = query.Where(a => a.ProviderId == providerId);
        }

        if (request.PolicyholderId is { } policyholderId)
        {
            query = query.Where(a => a.PolicyholderId == policyholderId);
        }

        if (request.IntermediaryId is { } intermediaryId)
        {
            query = query.Where(a => a.IntermediaryId == intermediaryId);
        }

        if (request.Status is { } status)
        {
            query = query.Where(a => a.Status == status);
        }

        if (request.DateFrom is { } from)
        {
            query = query.Where(a => a.AuthorizationDate >= from);
        }

        if (request.DateTo is { } to)
        {
            query = query.Where(a => a.AuthorizationDate <= to);
        }

        return query;
    }
}

internal sealed class AuthorizationSummaryRow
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

    public Money TotalClaimedAmount { get; init; }

    public Money TotalInsurerAmount { get; init; }

    public Money TotalAffiliateAmount { get; init; }
}

internal sealed class ListAuthorizationsProfile : Profile
{
    public ListAuthorizationsProfile()
    {
        CreateMap<AuthorizationSummaryRow, AuthorizationSummaryDto>();
    }
}
