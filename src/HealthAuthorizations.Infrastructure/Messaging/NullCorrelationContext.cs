using HealthAuthorizations.Application.Abstractions;

namespace HealthAuthorizations.Infrastructure.Messaging;

/// <summary>Default used outside an HTTP request (migrations, background jobs, tests).</summary>
internal sealed class NullCorrelationContext : ICorrelationContext
{
    public string? CorrelationId => null;
}
