using System.Globalization;
using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.Domain.ValueObjects;

/// <summary>Percentage between 0 and 100 with up to two decimals.</summary>
public readonly record struct Percentage
{
    private Percentage(decimal value)
    {
        Value = value;
    }

    public decimal Value { get; }

    /// <summary>What is left to reach 100 %.</summary>
    public Percentage Complement => new(100m - Value);

    public static Percentage Create(decimal value)
    {
        if (value is < 0m or > 100m || decimal.Round(value, 2) != value)
        {
            throw new DomainException(
                ErrorCodes.InvalidPercentage,
                "El porcentaje debe estar entre 0 y 100 con un máximo de dos decimales.");
        }

        return new Percentage(value);
    }

    public override string ToString() => Value.ToString("0.##", CultureInfo.InvariantCulture) + " %";
}
