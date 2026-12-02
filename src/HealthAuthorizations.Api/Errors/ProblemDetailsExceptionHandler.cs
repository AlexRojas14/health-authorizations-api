using FluentValidation;
using HealthAuthorizations.Application.Common.Exceptions;
using HealthAuthorizations.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace HealthAuthorizations.Api.Errors;

/// <summary>
/// Turns exceptions into RFC 9457 problem details with a stable <c>code</c> that
/// clients can rely on. Unexpected errors never expose internal details.
/// </summary>
internal sealed partial class ProblemDetailsExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ProblemDetailsExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            ValidationException ex => Validation(ex),
            NotFoundException ex => Problem(StatusCodes.Status404NotFound, "Recurso no encontrado", ex.Message, ApiErrorCodes.NotFound),
            ConcurrencyConflictException ex => Problem(
                StatusCodes.Status412PreconditionFailed, "Versión desactualizada", ex.Message, ApiErrorCodes.ConcurrencyConflict),
            UniqueConstraintViolationException => Problem(
                StatusCodes.Status409Conflict,
                "Conflicto",
                "Ya existe un registro con los mismos datos únicos.",
                ApiErrorCodes.Duplicate),
            DomainConflictException ex => Problem(StatusCodes.Status409Conflict, "Conflicto", ex.Message, ex.Code),
            DomainException ex => Problem(
                StatusCodes.Status422UnprocessableEntity, "Regla de negocio incumplida", ex.Message, ex.Code),
            BadHttpRequestException ex => Problem(
                ex.StatusCode, "Solicitud inválida", "El cuerpo o los parámetros de la solicitud no son válidos.", ApiErrorCodes.BadRequest),
            _ => null,
        };

        if (problem is null)
        {
            LogUnhandled(exception, httpContext.Request.Method, httpContext.Request.Path);
            problem = Problem(
                StatusCodes.Status500InternalServerError,
                "Error interno",
                "Ocurrió un error inesperado. Si persiste, contacte al soporte indicando el traceId.",
                ApiErrorCodes.InternalError);
        }

        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static ProblemDetails Problem(int status, string title, string detail, string code) => new()
    {
        Status = status,
        Title = title,
        Detail = detail,
        Extensions = { ["code"] = code },
    };

    private static HttpValidationProblemDetails Validation(ValidationException exception)
    {
        var errors = exception.Errors
            .GroupBy(e => ToJsonPath(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());

        return new HttpValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Datos inválidos",
            Detail = "Uno o más campos no son válidos.",
            Extensions = { ["code"] = ApiErrorCodes.ValidationFailed },
        };
    }

    /// <summary><c>Services[0].ClaimedAmount</c> → <c>services[0].claimedAmount</c>, as named in the JSON.</summary>
    internal static string ToJsonPath(string propertyName) =>
        string.Join('.', propertyName.Split('.').Select(segment =>
            segment.Length == 0 ? segment : string.Concat(char.ToLowerInvariant(segment[0]).ToString(), segment[1..])));

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception processing {Method} {Path}")]
    private partial void LogUnhandled(Exception exception, string method, string path);
}

/// <summary>Codes produced by the API itself (business codes come from the domain and application).</summary>
internal static class ApiErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string NotFound = "NOT_FOUND";
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";
    public const string Duplicate = "DUPLICATE";
    public const string BadRequest = "BAD_REQUEST";
    public const string PreconditionRequired = "PRECONDITION_REQUIRED";
    public const string InternalError = "INTERNAL_ERROR";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string Forbidden = "FORBIDDEN";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string TooManyRequests = "TOO_MANY_REQUESTS";
    public const string Timeout = "TIMEOUT";
}
