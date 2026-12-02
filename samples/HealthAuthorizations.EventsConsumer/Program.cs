using HealthAuthorizations.EventsConsumer;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<ConsumerOptions>()
    .Bind(builder.Configuration.GetSection(ConsumerOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.Password), "RabbitMq:Password is required (user-secrets or environment).")
    .ValidateOnStart();
builder.Services.AddSingleton<ProcessedMessages>();
builder.Services.AddHostedService<AuthorizationEventsConsumer>();

// Traces continue the one started by the API request, read from the message headers.
var telemetry = builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService(AuthorizationEventsConsumer.ServiceName))
    .WithTracing(tracing => tracing.AddSource(AuthorizationEventsConsumer.ServiceName))
    .WithLogging(_ => { }, options => options.IncludeScopes = true);

if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
{
    telemetry.UseOtlpExporter();
}

await builder.Build().RunAsync();
