using System.Globalization;
using System.Text;

namespace HealthAuthorizations.Application.Common.Pagination;

/// <summary>Page of a keyset (cursor) paginated listing.</summary>
public sealed record CursorPage<T>(IReadOnlyList<T> Items, int PageSize, string? NextCursor)
{
    public bool HasMore => NextCursor is not null;
}

/// <summary>Page of an offset paginated listing, used for small catalogs.</summary>
public sealed record PagedList<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>
/// Position of the last item of a page in the (AuthorizationDate DESC, Id DESC) order.
/// Encoded as Base64URL so clients treat it as an opaque value.
/// </summary>
public sealed record KeysetCursor(DateOnly Date, long Id)
{
    private const string DateFormat = "yyyy-MM-dd";

    public string Encode()
    {
        var raw = string.Create(CultureInfo.InvariantCulture, $"{Date.ToString(DateFormat, CultureInfo.InvariantCulture)}|{Id}");
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static bool TryDecode(string? value, out KeysetCursor? cursor)
    {
        cursor = null;
        if (string.IsNullOrWhiteSpace(value) || value.Length > 64)
        {
            return false;
        }

        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');

        var buffer = new byte[48];
        if (!Convert.TryFromBase64String(base64, buffer, out var written))
        {
            return false;
        }

        var parts = Encoding.UTF8.GetString(buffer, 0, written).Split('|');
        if (parts.Length == 2
            && DateOnly.TryParseExact(parts[0], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            cursor = new KeysetCursor(date, id);
            return true;
        }

        return false;
    }
}
