using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace HealthAuthorizations.Api.Security;

/// <summary>Access token returned by <c>POST /auth/token</c>.</summary>
/// <param name="AccessToken">JWT para el encabezado <c>Authorization: Bearer</c>.</param>
/// <param name="TokenType">Siempre <c>Bearer</c>.</param>
/// <param name="ExpiresIn">Segundos de validez.</param>
/// <param name="Roles">Roles del usuario.</param>
public sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresIn, IReadOnlyList<string> Roles);

/// <summary>Checks demo credentials and issues signed JWTs.</summary>
public sealed class TokenService(
    IOptions<JwtOptions> jwtOptions,
    IOptionsMonitor<UserAccountsOptions> accounts,
    TimeProvider timeProvider)
{
    public const string NameClaim = JwtRegisteredClaimNames.Sub;
    public const string RoleClaim = "role";

    private readonly PasswordHasher<UserAccount> _hasher = new();

    /// <summary>
    /// Hash verified when the user does not exist, so the response time does not reveal
    /// which user names are valid.
    /// </summary>
    private static readonly string DummyHash = new PasswordHasher<UserAccount>().HashPassword(new UserAccount(), "unused");

    public TokenResponse? Authenticate(string userName, string password)
    {
        var account = accounts.CurrentValue.Users
            .FirstOrDefault(u => string.Equals(u.UserName, userName.Trim(), StringComparison.OrdinalIgnoreCase));

        var result = _hasher.VerifyHashedPassword(account ?? new UserAccount(), account?.PasswordHash ?? DummyHash, password);
        return account is not null && result != PasswordVerificationResult.Failed ? Issue(account) : null;
    }

    private TokenResponse Issue(UserAccount account)
    {
        var options = jwtOptions.Value;
        var now = timeProvider.GetUtcNow();
        var lifetime = TimeSpan.FromMinutes(options.LifetimeMinutes);

        var claims = new List<Claim>
        {
            new(NameClaim, account.UserName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        claims.AddRange(account.Roles.Select(role => new Claim(RoleClaim, role)));

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = now.Add(lifetime).UtcDateTime,
            SigningCredentials = new SigningCredentials(CreateSigningKey(options), SecurityAlgorithms.HmacSha256),
        });

        return new TokenResponse(token, "Bearer", (int)lifetime.TotalSeconds, account.Roles);
    }

    public static SymmetricSecurityKey CreateSigningKey(JwtOptions options) =>
        new(Encoding.UTF8.GetBytes(options.SigningKey));
}
