using Asp.Versioning;
using HealthAuthorizations.Api.Contracts;
using HealthAuthorizations.Api.Security;
using HealthAuthorizations.Application.Authorizations.ChangeStatus;
using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Application.Authorizations.Create;
using HealthAuthorizations.Application.Authorizations.Get;
using HealthAuthorizations.Application.Authorizations.List;
using HealthAuthorizations.Application.Authorizations.Update;
using HealthAuthorizations.Application.Common.Pagination;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HealthAuthorizations.Api.Controllers;

/// <summary>Registro, consulta, modificación y desactivación de autorizaciones.</summary>
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/authorizations")]
[Tags("Autorizaciones")]
[Authorize(Policy = Policies.Read)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
public sealed class AuthorizationsController(ISender sender) : ApiControllerBase(sender)
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string IdempotentReplayedHeader = "Idempotent-Replayed";

    /// <summary>Listar autorizaciones</summary>
    /// <remarks>
    /// Ordenadas de la más reciente a la más antigua, con paginación por cursor: use el valor
    /// <c>nextCursor</c> de la respuesta para pedir la página siguiente. El costo de cada página es constante.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType<CursorPage<AuthorizationSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<CursorPage<AuthorizationSummaryDto>>> List(
        [FromQuery] ListAuthorizationsParameters parameters,
        CancellationToken cancellationToken)
    {
        var page = await Sender.Send(
            new ListAuthorizationsQuery
            {
                Number = parameters.Number,
                AffiliateId = parameters.AffiliateId,
                ProviderId = parameters.ProviderId,
                PolicyholderId = parameters.PolicyholderId,
                IntermediaryId = parameters.IntermediaryId,
                Status = parameters.Status,
                DateFrom = parameters.DateFrom,
                DateTo = parameters.DateTo,
                Cursor = parameters.Cursor,
                PageSize = parameters.PageSize ?? ListAuthorizationsQuery.DefaultPageSize,
            },
            cancellationToken);

        return Ok(page);
    }

    /// <summary>Consultar el detalle de una autorización</summary>
    /// <remarks>Devuelve el encabezado <c>ETag</c> con la versión, necesaria para modificarla.</remarks>
    [HttpGet("{id:long}")]
    [ProducesResponseType<AuthorizationDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<AuthorizationDetailDto>> GetById(long id, CancellationToken cancellationToken)
    {
        var authorization = await Sender.Send(new GetAuthorizationByIdQuery(id), cancellationToken);
        SetETag(authorization.Version);

        return MatchesIfNoneMatch(authorization.Version)
            ? StatusCode(StatusCodes.Status304NotModified)
            : Ok(authorization);
    }

    /// <summary>Registrar una autorización</summary>
    /// <remarks>
    /// La aseguradora cubre el porcentaje de la política vigente (70 % por defecto) y el afiliado el resto.
    /// Envíe <c>Idempotency-Key</c> para que los reintentos no creen duplicados: repetir la misma solicitud
    /// devuelve la autorización original con <c>200</c> y <c>Idempotent-Replayed: true</c>.
    /// </remarks>
    /// <param name="request">Datos de la autorización.</param>
    /// <param name="idempotencyKey">Clave única por operación (por ejemplo, un GUID) para reintentos seguros.</param>
    /// <param name="cancellationToken">Cancelación de la solicitud.</param>
    [HttpPost]
    [Authorize(Policy = Policies.Write)]
    [ProducesResponseType<AuthorizationDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<AuthorizationDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult<AuthorizationDetailDto>> Create(
        AuthorizationRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var result = await Sender.Send(
            new CreateAuthorizationCommand(
                request.AffiliateId,
                request.ProviderId,
                request.AuthorizationDate,
                request.Diagnosis,
                request.Notes,
                request.Services ?? [],
                idempotencyKey),
            cancellationToken);

        var authorization = result.Authorization;
        SetETag(authorization.Version);

        if (!result.Created)
        {
            Response.Headers[IdempotentReplayedHeader] = "true";
            return Ok(authorization);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = authorization.Id, version = RouteData.Values["version"] },
            authorization);
    }

    /// <summary>Modificar una autorización activa</summary>
    /// <remarks>Requiere <c>If-Match</c> con el <c>ETag</c> vigente; si otro usuario la modificó responde <c>412</c>.</remarks>
    [HttpPut("{id:long}")]
    [Authorize(Policy = Policies.Write)]
    [ProducesResponseType<AuthorizationDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status412PreconditionFailed, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired, "application/problem+json")]
    public async Task<ActionResult<AuthorizationDetailDto>> Update(
        long id,
        AuthorizationRequest request,
        CancellationToken cancellationToken)
    {
        if (ExpectedVersion() is not { } expectedVersion)
        {
            return PreconditionRequired();
        }

        var authorization = await Sender.Send(
            new UpdateAuthorizationCommand(
                id,
                expectedVersion,
                request.AffiliateId,
                request.ProviderId,
                request.AuthorizationDate,
                request.Diagnosis,
                request.Notes,
                request.Services ?? []),
            cancellationToken);

        SetETag(authorization.Version);
        return Ok(authorization);
    }

    /// <summary>Cambiar el estado (desactivar) una autorización</summary>
    /// <remarks>
    /// Las autorizaciones no se eliminan: al desactivarlas se conservan con el motivo para el historial.
    /// Requiere <c>If-Match</c> con el <c>ETag</c> vigente.
    /// </remarks>
    [HttpPatch("{id:long}/status")]
    [Authorize(Policy = Policies.ChangeStatus)]
    [ProducesResponseType<AuthorizationDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status412PreconditionFailed, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired, "application/problem+json")]
    public async Task<ActionResult<AuthorizationDetailDto>> ChangeStatus(
        long id,
        ChangeStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (ExpectedVersion() is not { } expectedVersion)
        {
            return PreconditionRequired();
        }

        var authorization = await Sender.Send(
            new ChangeAuthorizationStatusCommand(id, expectedVersion, request.Status, request.Reason),
            cancellationToken);

        SetETag(authorization.Version);
        return Ok(authorization);
    }
}
