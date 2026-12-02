namespace HealthAuthorizations.Application.Common.Concurrency;

/// <summary>
/// Opaque version of an aggregate (SQL Server <c>rowversion</c>) exchanged with
/// clients as a Base64 string, typically through the <c>ETag</c>/<c>If-Match</c> headers.
/// </summary>
public static class ConcurrencyToken
{
    /// <summary>Name of the shadow property that holds the row version.</summary>
    public const string PropertyName = "RowVersion";

    private const int RowVersionLength = 8;

    public static string Encode(byte[] version) => Convert.ToBase64String(version);

    public static bool TryDecode(string? token, out byte[] version)
    {
        version = [];
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var buffer = new byte[RowVersionLength];
        if (!Convert.TryFromBase64String(token.Trim(), buffer, out var written) || written != RowVersionLength)
        {
            return false;
        }

        version = buffer;
        return true;
    }

    public static byte[] Decode(string token) =>
        TryDecode(token, out var version)
            ? version
            : throw new ArgumentException("La versión indicada no es válida.", nameof(token));
}

internal static class ConcurrencyTokenExtensions
{
    /// <summary>
    /// Fails fast when the client's version is already outdated. A change that
    /// happens after this check is still caught by the rowversion on save.
    /// </summary>
    public static void EnsureVersion(this Abstractions.IApplicationDbContext db, object entity, string expectedVersion)
    {
        if (!db.GetConcurrencyToken(entity).AsSpan().SequenceEqual(ConcurrencyToken.Decode(expectedVersion)))
        {
            throw new Exceptions.ConcurrencyConflictException();
        }
    }
}
