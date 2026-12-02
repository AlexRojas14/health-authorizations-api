using System.Diagnostics;
using System.Text.RegularExpressions;

namespace HealthAuthorizations.Api.Reliability;

/// <summary>
/// Gives every request a correlation id: the one sent by the caller in
/// <c>X-Correlation-Id</c> (so a chain of services shares it) or a new one.
/// It is returned in the response, added to every log entry of the request,
/// to the trace and to problem details, so a support ticket can be followed end to end.
/// </summary>
internal sealed partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = IsValid(context.Request.Headers[HeaderName].ToString(), out var received)
            ? received
            : Guid.NewGuid().ToString("N");

        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        Activity.Current?.SetTag("correlation.id", correlationId);
        Activity.Current?.AddBaggage(ItemKey, correlationId);

        using (logger.BeginScope(new Dictionary<string, object> { [ItemKey] = correlationId }))
        {
            await next(context);
        }
    }

    public static string? Get(HttpContext context) => context.Items[ItemKey] as string;

    /// <summary>Caller values are echoed in headers and logs, so only short, safe ids are accepted.</summary>
    private static bool IsValid(string value, out string correlationId)
    {
        correlationId = value.Trim();
        return correlationId.Length is > 0 and <= 64 && SafeId().IsMatch(correlationId);
    }

    [GeneratedRegex("^[A-Za-z0-9._-]+$")]
    private static partial Regex SafeId();
}
