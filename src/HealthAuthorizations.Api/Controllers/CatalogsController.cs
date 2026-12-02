using Asp.Versioning;
using HealthAuthorizations.Api.Contracts;
using HealthAuthorizations.Api.Security;
using HealthAuthorizations.Application.Catalogs;
using HealthAuthorizations.Application.Common.Pagination;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HealthAuthorizations.Api.Controllers;

/// <summary>Catálogos de solo lectura usados para registrar autorizaciones.</summary>
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}")]
[Tags("Catálogos")]
[Authorize(Policy = Policies.Read)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
public sealed class CatalogsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Tipos de servicio</summary>
    /// <param name="onlyActive">Solo elementos activos.</param>
    /// <param name="cancellationToken">Cancelación de la solicitud.</param>
    [HttpGet("service-types")]
    public Task<IReadOnlyList<CatalogItemDto>> ServiceTypes(bool? onlyActive, CancellationToken cancellationToken) =>
        GetCatalogAsync(CatalogType.ServiceTypes, onlyActive, cancellationToken);

    /// <summary>Tipos de prestador</summary>
    /// <param name="onlyActive">Solo elementos activos.</param>
    /// <param name="cancellationToken">Cancelación de la solicitud.</param>
    [HttpGet("provider-types")]
    public Task<IReadOnlyList<CatalogItemDto>> ProviderTypes(bool? onlyActive, CancellationToken cancellationToken) =>
        GetCatalogAsync(CatalogType.ProviderTypes, onlyActive, cancellationToken);

    /// <summary>Intermediarios</summary>
    /// <param name="onlyActive">Solo elementos activos.</param>
    /// <param name="cancellationToken">Cancelación de la solicitud.</param>
    [HttpGet("intermediaries")]
    public Task<IReadOnlyList<CatalogItemDto>> Intermediaries(bool? onlyActive, CancellationToken cancellationToken) =>
        GetCatalogAsync(CatalogType.Intermediaries, onlyActive, cancellationToken);

    /// <summary>Contratantes</summary>
    /// <param name="onlyActive">Solo elementos activos.</param>
    /// <param name="cancellationToken">Cancelación de la solicitud.</param>
    [HttpGet("policyholders")]
    public Task<IReadOnlyList<CatalogItemDto>> Policyholders(bool? onlyActive, CancellationToken cancellationToken) =>
        GetCatalogAsync(CatalogType.Policyholders, onlyActive, cancellationToken);

    /// <summary>Prestadores</summary>
    /// <param name="providerTypeId">Solo prestadores de este tipo.</param>
    /// <param name="onlyActive">Solo prestadores activos.</param>
    /// <param name="cancellationToken">Cancelación de la solicitud.</param>
    [HttpGet("providers")]
    public async Task<IReadOnlyList<ProviderDto>> Providers(
        int? providerTypeId,
        bool? onlyActive,
        CancellationToken cancellationToken) =>
        await Sender.Send(new GetProvidersQuery(providerTypeId, onlyActive ?? false), cancellationToken);

    /// <summary>Buscar afiliados</summary>
    /// <remarks>Búsqueda paginada; cada afiliado incluye su contratante e intermediario.</remarks>
    [HttpGet("affiliates")]
    [ProducesResponseType<PagedList<AffiliateDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<PagedList<AffiliateDto>> Affiliates(
        [FromQuery] SearchAffiliatesParameters parameters,
        CancellationToken cancellationToken) =>
        await Sender.Send(
            new SearchAffiliatesQuery
            {
                Search = parameters.Search,
                PolicyholderId = parameters.PolicyholderId,
                OnlyActive = parameters.OnlyActive ?? false,
                Page = parameters.Page ?? 1,
                PageSize = parameters.PageSize ?? 20,
            },
            cancellationToken);

    /// <summary>Políticas de distribución de montos</summary>
    /// <remarks>
    /// Porcentaje que cubre la aseguradora y el que paga el afiliado, por vigencia y, opcionalmente,
    /// por tipo de servicio. Cambiar la regla es agregar una política, sin desplegar código.
    /// </remarks>
    [HttpGet("cost-sharing-policies")]
    public async Task<IReadOnlyList<CostSharingPolicyDto>> CostSharingPolicies(CancellationToken cancellationToken) =>
        await Sender.Send(new GetCostSharingPoliciesQuery(), cancellationToken);

    private Task<IReadOnlyList<CatalogItemDto>> GetCatalogAsync(
        CatalogType type,
        bool? onlyActive,
        CancellationToken cancellationToken) =>
        Sender.Send(new GetCatalogQuery(type, onlyActive ?? false), cancellationToken);
}
