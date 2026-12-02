using System.Text.Json;
using HealthAuthorizations.Api.Errors;
using HealthAuthorizations.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HealthAuthorizations.Api.Reliability;

/// <summary>Health probes, request timeouts and graceful shutdown.</summary>
internal static class ReliabilitySetup
{
    public const string LivenessPath = "/health/live";
    public const string ReadinessPath = "/health/ready";
    private const string ReadyTag = "ready";

    public static IServiceCollection AddReliability(this IServiceCollection services, IConfiguration configuration)
    {
        // Liveness has no checks: it only says the process answers. Readiness checks the
        // dependencies, so Kubernetes stops sending traffic while SQL Server is down
        // instead of restarting healthy pods.
        services.AddHealthChecks().AddInfrastructureHealthChecks(ReadyTag);

        var timeout = TimeSpan.FromSeconds(configuration.GetValue("Reliability:RequestTimeoutSeconds", 30));
        services.AddRequestTimeouts(options => options.DefaultPolicy = new RequestTimeoutPolicy
        {
            Timeout = timeout,
            TimeoutStatusCode = StatusCodes.Status504GatewayTimeout,
            WriteTimeoutResponse = WriteTimeoutAsync,
        });

        // On SIGTERM, in-flight requests get time to finish before the process exits.
        services.Configure<HostOptions>(options =>
            options.ShutdownTimeout = TimeSpan.FromSeconds(configuration.GetValue("Reliability:ShutdownTimeoutSeconds", 30)));

        return services;
    }

    public static WebApplication MapHealthEndpoints(this WebApplication app)
    {
        app.MapHealthChecks(LivenessPath, new HealthCheckOptions { Predicate = _ => false, ResponseWriter = WriteHealthAsync })
            .AllowAnonymous()
            .DisableRateLimiting()
            .DisableRequestTimeout();

        app.MapHealthChecks(ReadinessPath, new HealthCheckOptions
            {
                Predicate = check => check.Tags.Contains(ReadyTag),
                ResponseWriter = WriteHealthAsync,
            })
            .AllowAnonymous()
            .DisableRateLimiting()
            .DisableRequestTimeout();

        return app;
    }

    private static Task WriteHealthAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        context.Response.Headers.CacheControl = "no-store";

        var body = new
        {
            status = report.Status.ToString(),
            durationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 1),
            checks = report.Entries.ToDictionary(
                entry => entry.Key,
                entry => new
                {
                    status = entry.Value.Status.ToString(),
                    description = entry.Value.Description,
                    durationMs = Math.Round(entry.Value.Duration.TotalMilliseconds, 1),
                }),
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonSerializerOptions.Web), context.RequestAborted);
    }

    private static Task WriteTimeoutAsync(HttpContext context) =>
        context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status504GatewayTimeout,
                Title = "Tiempo de espera agotado",
                Detail = "La solicitud tardó demasiado y fue cancelada. Si era una modificación, consulte el recurso antes de reintentar.",
                Extensions = { ["code"] = ApiErrorCodes.Timeout },
            },
        }).AsTask();
}
