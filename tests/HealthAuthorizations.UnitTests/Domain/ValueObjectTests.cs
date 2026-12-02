using System.Globalization;
using HealthAuthorizations.Domain.Common;
using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.UnitTests.Domain;

public class MoneyTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("0.01")]
    [InlineData("1500.75")]
    [InlineData("9999999999999999.99")]
    public void Create_WithValidValue_KeepsTheValue(string value)
    {
        var expected = decimal.Parse(value, CultureInfo.InvariantCulture);

        Money.Create(expected).Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData("-0.01", ErrorCodes.NegativeAmount)]
    [InlineData("10.001", ErrorCodes.InvalidAmountPrecision)]
    [InlineData("10000000000000000.00", ErrorCodes.AmountExceedsMaximum)]
    public void Create_WithInvalidValue_ThrowsDomainException(string value, string code)
    {
        var ex = Should.Throw<DomainException>(() => Money.Create(decimal.Parse(value, CultureInfo.InvariantCulture)));

        ex.Code.ShouldBe(code);
    }

    [Theory]
    [InlineData("1000", "70", "700.00")]
    [InlineData("333.33", "70", "233.33")]
    [InlineData("0.05", "70", "0.04")]
    [InlineData("0.15", "50", "0.08")]
    [InlineData("100", "0", "0")]
    [InlineData("100", "100", "100")]
    public void ApplyPercentage_RoundsToTwoDecimalsAwayFromZero(string amount, string percentage, string expected)
    {
        var result = Money.Create(decimal.Parse(amount, CultureInfo.InvariantCulture))
            .ApplyPercentage(Percentage.Create(decimal.Parse(percentage, CultureInfo.InvariantCulture)));

        result.Value.ShouldBe(decimal.Parse(expected, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Operators_AddAndSubtract()
    {
        var a = Money.Create(100.50m);
        var b = Money.Create(0.50m);

        (a + b).Value.ShouldBe(101m);
        (a - b).Value.ShouldBe(100m);
    }

    [Fact]
    public void Subtract_WithNegativeResult_ThrowsDomainException()
    {
        var ex = Should.Throw<DomainException>(() => Money.Create(1m) - Money.Create(2m));

        ex.Code.ShouldBe(ErrorCodes.NegativeAmount);
    }

    [Fact]
    public void ToString_UsesInvariantFormat()
    {
        Money.Create(1234.5m).ToString().ShouldBe("1234.50");
        Money.Zero.Value.ShouldBe(0m);
    }
}

public class PercentageTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("70")]
    [InlineData("33.33")]
    [InlineData("100")]
    public void Create_WithinRange_IsValid(string value)
    {
        var expected = decimal.Parse(value, CultureInfo.InvariantCulture);

        Percentage.Create(expected).Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("100.01")]
    [InlineData("70.001")]
    public void Create_OutOfRangeOrTooManyDecimals_ThrowsDomainException(string value)
    {
        var ex = Should.Throw<DomainException>(() => Percentage.Create(decimal.Parse(value, CultureInfo.InvariantCulture)));

        ex.Code.ShouldBe(ErrorCodes.InvalidPercentage);
    }

    [Fact]
    public void Complement_ReturnsWhatIsLeftToOneHundred()
    {
        var percentage = Percentage.Create(70m);

        percentage.Complement.Value.ShouldBe(30m);
        percentage.ToString().ShouldBe("70 %");
    }
}
