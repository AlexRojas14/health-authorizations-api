using HealthAuthorizations.Api.Reliability;
using HealthAuthorizations.Application.Abstractions;

namespace HealthAuthorizations.Api.Infrastructure;

/// <summary>Exposes the correlation id of the current HTTP request to the published events.</summary>
internal sealed class HttpContextCorrelationContext(IHttpContextAccessor httpContextAccessor) : ICorrelationContext
{
    public string? CorrelationId =>
        httpContextAccessor.HttpContext is { } context ? CorrelationIdMiddleware.Get(context) : null;
}
