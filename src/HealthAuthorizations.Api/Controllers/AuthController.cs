using Asp.Versioning;
using HealthAuthorizations.Api.Errors;
using HealthAuthorizations.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HealthAuthorizations.Api.Controllers;

/// <summary>Credenciales para obtener un token.</summary>
/// <param name="UserName">Usuario.</param>
/// <param name="Password">Contraseña.</param>
public sealed record TokenRequest(string? UserName, string? Password);

/// <summary>Emisión de tokens de acceso.</summary>
[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/auth")]
[Tags("Autenticación")]
[AllowAnonymous]
public sealed class AuthController(TokenService tokenService) : ControllerBase
{
    /// <summary>Obtener un token de acceso</summary>
    /// <remarks>
    /// Devuelve un JWT para enviar en <c>Authorization: Bearer &lt;token&gt;</c>.
    /// Roles: <c>Reader</c> consulta, <c>Operator</c> además registra y modifica, <c>Supervisor</c> además desactiva.
    /// Limitado por IP para frenar intentos de adivinar contraseñas.
    /// </remarks>
    [HttpPost("token")]
    [EnableRateLimiting(SecuritySetup.TokenRateLimitPolicy)]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public ActionResult<TokenResponse> Token(TokenRequest request)
    {
        var token = string.IsNullOrWhiteSpace(request.UserName) || string.IsNullOrEmpty(request.Password)
            ? null
            : tokenService.Authenticate(request.UserName, request.Password);

        if (token is not null)
        {
            return Ok(token);
        }

        var problem = ProblemDetailsFactory.CreateProblemDetails(
            HttpContext,
            StatusCodes.Status401Unauthorized,
            "Credenciales inválidas",
            detail: "El usuario o la contraseña no son correctos.");
        problem.Extensions["code"] = ApiErrorCodes.InvalidCredentials;

        return new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status401Unauthorized,
            ContentTypes = { "application/problem+json" },
        };
    }
}
