using Asp.Versioning;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace HealthAuthorizations.Api.OpenApi;

/// <summary>URL-segment API versioning, the OpenAPI document and the Scalar reference UI.</summary>
internal static class OpenApiSetup
{
    public const string DocumentName = "v1";

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        services
            .AddApiVersioning(options =>
            {
                options.DefaultApiVersion = new ApiVersion(1, 0);
                options.ReportApiVersions = true;
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'V";
                options.SubstituteApiVersionInUrl = true;
            })
            .AddOpenApi(options => options.Document.AddDocumentTransformer((document, _, _) =>
        {
            document.Info = new OpenApiInfo
            {
                Title = "API de Autorizaciones de Salud",
                Version = "1.0",
                Description =
                    "Gestión de autorizaciones de servicios de salud: registro, modificación, consulta, listado y " +
                    "desactivación, con catálogos de afiliados, prestadores, contratantes e intermediarios.\n\n" +
                    "- **Errores**: formato `application/problem+json` (RFC 9457) con un `code` estable.\n" +
                    "- **Concurrencia**: el detalle devuelve `ETag`; envíelo en `If-Match` para modificar.\n" +
                    "- **Idempotencia**: envíe `Idempotency-Key` al crear para que los reintentos no dupliquen.",
            };
            return Task.CompletedTask;
        }));

        return services;
    }

    public static WebApplication MapApiDocumentation(this WebApplication app)
    {
        app.MapOpenApi().WithDocumentPerVersion();
        app.MapScalarApiReference(options => options
            .WithTitle("API de Autorizaciones de Salud")
            .WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient));
        app.MapGet("/", () => Results.Redirect($"/scalar/{DocumentName}")).ExcludeFromDescription();
        return app;
    }
}
