using System.Text.Json.Serialization;
using HealthAuthorizations.Application.Authorizations.Common;
using HealthAuthorizations.Domain.Authorizations;

namespace HealthAuthorizations.Api.Contracts;

/// <summary>Cuerpo para registrar o modificar una autorización.</summary>
/// <param name="AffiliateId">Afiliado; el contratante y el intermediario se toman de él.</param>
/// <param name="ProviderId">Prestador que brinda los servicios.</param>
/// <param name="AuthorizationDate">Fecha de la autorización (no puede ser futura).</param>
/// <param name="Diagnosis">Diagnóstico (opcional).</param>
/// <param name="Notes">Observaciones (opcional).</param>
/// <param name="Services">Servicios solicitados: al menos uno.</param>
public sealed record AuthorizationRequest(
    [property: JsonRequired] int AffiliateId,
    [property: JsonRequired] int ProviderId,
    [property: JsonRequired] DateOnly AuthorizationDate,
    string? Diagnosis,
    string? Notes,
    IReadOnlyList<AuthorizationServiceInput>? Services);

/// <summary>Cuerpo para cambiar el estado de una autorización.</summary>
/// <param name="Status">Nuevo estado (<c>Inactive</c> para desactivar).</param>
/// <param name="Reason">Motivo del cambio; queda registrado en el historial.</param>
public sealed record ChangeStatusRequest([property: JsonRequired] AuthorizationStatus Status, string? Reason);

/// <summary>Filtros del listado de autorizaciones.</summary>
public sealed record ListAuthorizationsParameters
{
    /// <summary>Número exacto, por ejemplo <c>AUT-2026-00000001</c>.</summary>
    public string? Number { get; init; }

    public int? AffiliateId { get; init; }

    public int? ProviderId { get; init; }

    public int? PolicyholderId { get; init; }

    public int? IntermediaryId { get; init; }

    public AuthorizationStatus? Status { get; init; }

    /// <summary>Fecha de autorización desde (inclusive).</summary>
    public DateOnly? DateFrom { get; init; }

    /// <summary>Fecha de autorización hasta (inclusive).</summary>
    public DateOnly? DateTo { get; init; }

    /// <summary>Valor de <c>nextCursor</c> de la página anterior; vacío para la primera.</summary>
    public string? Cursor { get; init; }

    /// <summary>Tamaño de página (1 a 100, por defecto 20).</summary>
    public int? PageSize { get; init; }
}

/// <summary>Filtros de la búsqueda de afiliados.</summary>
public sealed record SearchAffiliatesParameters
{
    /// <summary>Inicio del número de afiliado, del documento o del apellido.</summary>
    public string? Search { get; init; }

    /// <summary>Solo afiliados de este contratante.</summary>
    public int? PolicyholderId { get; init; }

    /// <summary>Solo afiliados activos.</summary>
    public bool? OnlyActive { get; init; }

    /// <summary>Página (desde 1).</summary>
    public int? Page { get; init; }

    /// <summary>Tamaño de página (máximo 100).</summary>
    public int? PageSize { get; init; }
}
