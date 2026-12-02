using System.Globalization;
using HealthAuthorizations.Domain.Common;

namespace HealthAuthorizations.Domain.ValueObjects;

/// <summary>
/// Non-negative monetary amount with two decimals, compatible with <c>decimal(18,2)</c>.
/// Enforces the business rule "amounts cannot be negative".
/// </summary>
public readonly record struct Money
{
    /// <summary>Largest value that fits in a <c>decimal(18,2)</c> column.</summary>
    public const decimal MaxValue = 9_999_999_999_999_999.99m;

    private Money(decimal value)
    {
        Value = value;
    }

    public static Money Zero { get; } = new(0m);

    public decimal Value { get; }

    public static Money Create(decimal value)
    {
        if (value < 0)
        {
            throw new DomainException(ErrorCodes.NegativeAmount, "El monto no puede ser negativo.");
        }

        if (value > MaxValue)
        {
            throw new DomainException(ErrorCodes.AmountExceedsMaximum, "El monto excede el máximo permitido.");
        }

        if (decimal.Round(value, 2) != value)
        {
            throw new DomainException(ErrorCodes.InvalidAmountPrecision, "El monto admite como máximo dos decimales.");
        }

        return new Money(value);
    }

    public static Money operator +(Money left, Money right) => Create(left.Value + right.Value);

    public static Money operator -(Money left, Money right) => Create(left.Value - right.Value);

    /// <summary>
    /// Returns the given percentage of the amount, rounded to two decimals
    /// (midpoint away from zero).
    /// </summary>
    public Money ApplyPercentage(Percentage percentage) =>
        Create(Math.Round(Value * percentage.Value / 100m, 2, MidpointRounding.AwayFromZero));

    public override string ToString() => Value.ToString("0.00", CultureInfo.InvariantCulture);
}
