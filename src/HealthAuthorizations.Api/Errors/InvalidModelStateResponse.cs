using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace HealthAuthorizations.Api.Errors;

/// <summary>
/// Requests that cannot even be read (malformed JSON, wrong types, missing body) are
/// rejected by <c>[ApiController]</c> before reaching the use case. This keeps those
/// responses in the same problem details format, with a code and the field errors.
/// </summary>
internal static class InvalidModelStateResponse
{
    public static IActionResult Create(ActionContext context)
    {
        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(
            context.HttpContext,
            context.ModelState,
            StatusCodes.Status400BadRequest,
            "Solicitud inválida",
            detail: "El cuerpo o los parámetros de la solicitud no tienen el formato esperado.");
        problem.Extensions["code"] = ApiErrorCodes.BadRequest;

        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    }
}
