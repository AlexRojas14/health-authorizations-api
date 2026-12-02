using System.Text.Json.Serialization;
using HealthAuthorizations.Api.Errors;
using HealthAuthorizations.Api.Infrastructure;
using HealthAuthorizations.Api.Observability;
using HealthAuthorizations.Api.OpenApi;
using HealthAuthorizations.Api.Reliability;
using HealthAuthorizations.Api.Security;
using HealthAuthorizations.Application;
using HealthAuthorizations.Application.Abstractions;
using HealthAuthorizations.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = InvalidModelStateResponse.Create);

builder.AddObservability();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsCustomization.Customize);
builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();
builder.Services.AddApiDocumentation();
builder.Services.AddSecurity(builder.Configuration);
builder.Services.AddReliability(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
builder.Services.AddScoped<ICorrelationContext, HttpContextCorrelationContext>();
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

if (app.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
{
    await app.Services.ApplyMigrationsAsync();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSecurity();
app.UseRequestTimeouts();

app.MapControllers();
app.MapApiDocumentation();
app.MapHealthEndpoints();

await app.RunAsync();

/// <summary>Entry point, public so the API tests can host it with WebApplicationFactory.</summary>
public partial class Program
{
    protected Program()
    {
    }
}
