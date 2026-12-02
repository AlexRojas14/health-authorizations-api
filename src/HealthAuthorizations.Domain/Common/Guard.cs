namespace HealthAuthorizations.Domain.Common;

/// <summary>Basic validations shared by entities.</summary>
internal static class Guard
{
    public static string Required(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(ErrorCodes.RequiredField, $"El campo '{field}' es requerido.");
        }

        return value.Trim();
    }

    public static string? Optional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
