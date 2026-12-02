using HealthAuthorizations.Api.Errors;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace HealthAuthorizations.Api.Controllers;

/// <summary>
/// Base of the API controllers. Controllers only translate HTTP to commands and
/// queries; the business logic lives in the application layer.
/// </summary>
[ApiController]
public abstract class ApiControllerBase(ISender sender) : ControllerBase
{
    protected ISender Sender { get; } = sender;

    /// <summary>The version travels as a strong ETag: <c>"base64"</c>.</summary>
    protected static string ToETag(string version) => $"\"{version}\"";

    protected void SetETag(string version) => Response.Headers.ETag = ToETag(version);

    /// <summary>Version sent in <c>If-Match</c>, or <c>null</c> when the header is missing.</summary>
    protected string? ExpectedVersion()
    {
        var header = Request.Headers.IfMatch.ToString().Trim();
        if (header.Length == 0)
        {
            return null;
        }

        if (header.StartsWith("W/", StringComparison.Ordinal))
        {
            header = header[2..];
        }

        return header.Trim('"');
    }

    protected bool MatchesIfNoneMatch(string version) =>
        Request.Headers.IfNoneMatch.Any(value => value == ToETag(version) || value == "*");

    /// <summary>428: modifying without a version could silently overwrite someone else's changes.</summary>
    protected ObjectResult PreconditionRequired()
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(
            HttpContext,
            StatusCodes.Status428PreconditionRequired,
            "Falta la versión",
            detail: $"Envíe el encabezado {HeaderNames.IfMatch} con el ETag obtenido al consultar el recurso.");
        problem.Extensions["code"] = ApiErrorCodes.PreconditionRequired;

        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status428PreconditionRequired,
            ContentTypes = { "application/problem+json" },
        };
    }
}
