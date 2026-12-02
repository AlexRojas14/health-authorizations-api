using HealthAuthorizations.Application.Abstractions;

namespace HealthAuthorizations.Api.Infrastructure;

/// <summary>Reads the authenticated user from the current HTTP request.</summary>
internal sealed class HttpContextCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public const string SystemUser = "system";

    public string UserName =>
        httpContextAccessor.HttpContext?.User.Identity?.Name is { Length: > 0 } name ? name : SystemUser;
}
