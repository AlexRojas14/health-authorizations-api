using System.Globalization;
using AutoMapper;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Application.Common;
using HealthAuthorizations.Domain.Authorizations;
using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.Domain.CostSharing;
using Microsoft.EntityFrameworkCore;

namespace HealthAuthorizations.Application.Authorizations.Common;

/// <summary>
/// Loads what the aggregate needs to apply its rules and rejects references to
/// entities that do not exist (HTTP 422: the problem is in the request body).
/// </summary>
internal sealed class AuthorizationDataLoader(IApplicationDbContext db, IMapper mapper)
{
    public async Task<AuthorizationData> LoadAsync(IAuthorizationInput input, CancellationToken cancellationToken)
    {
        var affiliate = await db.Affiliates
            .AsNoTracking()
            .Include(a => a.Policyholder)
            .FirstOrDefaultAsync(a => a.Id == input.AffiliateId, cancellationToken)
            ?? throw new DomainException(
                ApplicationErrorCodes.AffiliateNotFound,
                string.Create(CultureInfo.InvariantCulture, $"El afiliado {input.AffiliateId} no existe."));

        var provider = await db.Providers
            .AsNoTracking()
            .Include(p => p.ProviderType!)
            .ThenInclude(t => t.AllowedServices)
            .FirstOrDefaultAsync(p => p.Id == input.ProviderId, cancellationToken)
            ?? throw new DomainException(
                ApplicationErrorCodes.ProviderNotFound,
                string.Create(CultureInfo.InvariantCulture, $"El prestador {input.ProviderId} no existe."));

        var requestedTypes = input.Services.Select(s => s.ServiceTypeId).Distinct().ToList();
        var existingTypes = await db.ServiceTypes
            .Where(t => requestedTypes.Contains(t.Id))
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);

        var missing = requestedTypes.Except(existingTypes).ToList();
        if (missing.Count > 0)
        {
            throw new DomainException(
                ApplicationErrorCodes.ServiceTypeNotFound,
                $"Los tipos de servicio no existen: {string.Join(", ", missing)}.");
        }

        return new AuthorizationData(
            affiliate,
            provider,
            input.AuthorizationDate,
            input.Diagnosis,
            input.Notes,
            mapper.Map<List<RequestedService>>(input.Services));
    }

    /// <summary>
    /// Policies are read on every write so a rule change in the database takes
    /// effect immediately. The table is tiny, so the cost is negligible.
    /// </summary>
    public async Task<ICostSharingPolicyResolver> LoadPolicyResolverAsync(CancellationToken cancellationToken) =>
        new CostSharingPolicyResolver(await db.CostSharingPolicies.AsNoTracking().ToListAsync(cancellationToken));
}
