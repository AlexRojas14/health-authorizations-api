using System.Data.Common;
using System.Reflection;
using HealthAuthorizations.Api.Reliability;
using HealthAuthorizations.Infrastructure.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace HealthAuthorizations.Api.Observability;

/// <summary>
/// Logs, traces and metrics. Serilog writes structured logs to the console (JSON outside
/// development, ready for any log collector) and forwards them to OpenTelemetry, which exports
/// logs, traces and metrics over OTLP to any compatible backend: the Aspire Dashboard locally,
/// or Azure Monitor, Grafana, Jaeger and others in a cluster, without changing code.
/// </summary>
internal static class ObservabilitySetup
{
    private const string SectionName = "Observability";

    public static WebApplicationBuilder AddObservability(this WebApplicationBuilder builder)
    {
        var configuration = builder.Configuration;
        var jsonConsole = !string.Equals(configuration[$"{SectionName}:ConsoleFormat"], "text", StringComparison.OrdinalIgnoreCase);

        // Serilog is the only console writer; the OpenTelemetry provider below receives the same events.
        builder.Logging.ClearProviders();
        builder.Services.AddSerilog(
            (services, logger) =>
            {
                logger
                    .ReadFrom.Configuration(configuration)
                    .ReadFrom.Services(services)
                    .Enrich.FromLogContext()
                    .Enrich.WithProperty("Application", HealthAuthorizationsTelemetry.ServiceName);

                if (jsonConsole)
                {
                    logger.WriteTo.Console(new RenderedCompactJsonFormatter());
                }
                else
                {
                    logger.WriteTo.Console(
                        outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj} {Properties:j}{NewLine}{Exception}",
                        formatProvider: System.Globalization.CultureInfo.InvariantCulture);
                }
            },
            writeToProviders: true);

        var otlpEndpoint = configuration[$"{SectionName}:OtlpEndpoint"];
        var exportEnabled = !string.IsNullOrWhiteSpace(otlpEndpoint)
            || !string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(
                    HealthAuthorizationsTelemetry.ServiceName,
                    serviceVersion: Assembly.GetExecutingAssembly().GetName().Version?.ToString())
                .AddAttributes([new("deployment.environment.name", builder.Environment.EnvironmentName)]))
            .WithTracing(tracing => tracing
                .AddSource(HealthAuthorizationsTelemetry.SourceName, "RabbitMQ.Client.Publisher")
                .AddAspNetCoreInstrumentation(options =>
                {
                    // Probes run every few seconds and would bury the real traffic.
                    options.Filter = context => !context.Request.Path.StartsWithSegments("/health");
                    options.RecordException = true;
                })
                .AddHttpClientInstrumentation()
                .AddSqlClientInstrumentation(options =>
                {
                    // Parameter values are not recorded (they may hold personal data), only the statement.
                    options.Filter = command =>
                        command is not DbCommand { CommandText: var text }
                        || !text.Contains(HealthAuthorizationsTelemetry.OutboxPollingTag, StringComparison.Ordinal);
                }))
            .WithMetrics(metrics => metrics
                .AddMeter(HealthAuthorizationsTelemetry.SourceName, "Microsoft.EntityFrameworkCore")
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddSqlClientInstrumentation())
            .WithLogging(_ => { }, options =>
            {
                options.IncludeScopes = true;
                options.IncludeFormattedMessage = true;
            });

        if (exportEnabled)
        {
            if (string.IsNullOrWhiteSpace(otlpEndpoint))
            {
                telemetry.UseOtlpExporter();
            }
            else
            {
                telemetry.UseOtlpExporter(OpenTelemetry.Exporter.OtlpExportProtocol.Grpc, new Uri(otlpEndpoint));
            }
        }

        return builder;
    }

    /// <summary>
    /// One summary line per request (method, route, status, duration, user, correlation id),
    /// instead of the several lines ASP.NET Core writes by default. The query string is not
    /// logged because it may carry personal data (for example affiliate searches).
    /// </summary>
    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder app) =>
        app.UseSerilogRequestLogging(options =>
        {
            options.GetLevel = LevelFor;

            options.EnrichDiagnosticContext = (diagnostics, context) =>
            {
                diagnostics.Set("CorrelationId", CorrelationIdMiddleware.Get(context));
                diagnostics.Set("UserName", context.User.Identity?.Name ?? "anonymous");
                if (context.GetEndpoint()?.DisplayName is { } endpoint)
                {
                    diagnostics.Set("Endpoint", endpoint);
                }
            };
        });

    private static LogEventLevel LevelFor(HttpContext context, double elapsedMilliseconds, Exception? exception)
    {
        if (exception is not null || context.Response.StatusCode >= 500)
        {
            return LogEventLevel.Error;
        }

        // Probes are only logged when they fail.
        return context.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Verbose : LogEventLevel.Information;
    }
}
