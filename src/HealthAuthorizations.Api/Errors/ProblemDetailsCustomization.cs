using HealthAuthorizations.Api.Reliability;

namespace HealthAuthorizations.Api.Errors;

/// <summary>
/// Applied to every problem details response, including the empty 401/403/404/405
/// responses that the framework turns into problem details: adds the trace id, the
/// instance and, when missing, a Spanish detail and a stable code.
/// </summary>
internal static class ProblemDetailsCustomization
{
    public static void Customize(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        var http = context.HttpContext;

        problem.Instance ??= $"{http.Request.Method} {http.Request.Path}";
        problem.Extensions.TryAdd("traceId", http.TraceIdentifier);
        if (CorrelationIdMiddleware.Get(http) is { } correlationId)
        {
            problem.Extensions.TryAdd("correlationId", correlationId);
        }

        if (problem.Extensions.ContainsKey("code"))
        {
            return;
        }

        var (code, title, detail) = problem.Status switch
        {
            StatusCodes.Status401Unauthorized => (
                ApiErrorCodes.Unauthorized,
                "No autenticado",
                "Debe autenticarse con un token válido (Authorization: Bearer <token>)."),
            StatusCodes.Status403Forbidden => (
                ApiErrorCodes.Forbidden,
                "Acceso denegado",
                "Su rol no tiene permiso para realizar esta operación."),
            StatusCodes.Status404NotFound => (ApiErrorCodes.NotFound, "Recurso no encontrado", "La ruta solicitada no existe."),
            StatusCodes.Status405MethodNotAllowed => (
                ApiErrorCodes.BadRequest,
                "Método no permitido",
                "El método HTTP no está permitido para esta ruta."),
            _ => (null, null, null),
        };

        if (code is not null)
        {
            problem.Extensions["code"] = code;
            problem.Title = title;
            problem.Detail ??= detail;
        }
    }
}
