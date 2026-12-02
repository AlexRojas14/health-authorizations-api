using System.ComponentModel.DataAnnotations;

namespace HealthAuthorizations.Api.Security;

/// <summary>Roles of the API, from least to most privileged.</summary>
public static class Roles
{
    /// <summary>Consulta: only reads authorizations and catalogs.</summary>
    public const string Reader = "Reader";

    /// <summary>Operador: also registers and modifies authorizations.</summary>
    public const string Operator = "Operator";

    /// <summary>Supervisor: also deactivates authorizations.</summary>
    public const string Supervisor = "Supervisor";
}

/// <summary>Authorization policies used by the controllers.</summary>
public static class Policies
{
    public const string Read = "authorizations:read";
    public const string Write = "authorizations:write";
    public const string ChangeStatus = "authorizations:change-status";
}

/// <summary>Token signing settings (<c>Jwt</c> section). The key is a secret: never in appsettings.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    /// <summary>HMAC-SHA256 key, at least 32 characters (256 bits).</summary>
    [Required]
    [MinLength(32)]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 1440)]
    public int LifetimeMinutes { get; init; } = 60;
}

/// <summary>
/// Demo accounts (<c>Authentication</c> section) with PBKDF2 password hashes. In a real
/// deployment users come from an identity provider (Entra ID, Keycloak) and the API only
/// validates its tokens; the token endpoint exists so the evaluation is self-contained.
/// </summary>
public sealed class UserAccountsOptions
{
    public const string SectionName = "Authentication";

    public List<UserAccount> Users { get; init; } = [];
}

public sealed class UserAccount
{
    public string UserName { get; init; } = string.Empty;

    /// <summary>ASP.NET Core Identity v3 hash (PBKDF2-HMAC-SHA512, 100 000 iterations).</summary>
    public string PasswordHash { get; init; } = string.Empty;

    public List<string> Roles { get; init; } = [];
}

/// <summary>Request limits (<c>RateLimiting</c> section).</summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Token requests per client IP and window: slows down password guessing.</summary>
    [Range(1, int.MaxValue)]
    public int TokenPermitLimit { get; init; } = 5;

    /// <summary>Requests per user (or IP when anonymous) and window for the rest of the API.</summary>
    [Range(1, int.MaxValue)]
    public int ApiPermitLimit { get; init; } = 300;

    [Range(1, 3600)]
    public int WindowSeconds { get; init; } = 60;
}
