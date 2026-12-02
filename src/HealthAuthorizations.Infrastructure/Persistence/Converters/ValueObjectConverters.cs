using HealthAuthorizations.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HealthAuthorizations.Infrastructure.Persistence.Converters;

/// <summary>Stores <see cref="Money"/> as <c>decimal(18,2)</c>; reading goes through its validation.</summary>
internal sealed class MoneyConverter() : ValueConverter<Money, decimal>(
    money => money.Value,
    value => Money.Create(value));

/// <summary>Stores <see cref="Percentage"/> as <c>decimal(5,2)</c>.</summary>
internal sealed class PercentageConverter() : ValueConverter<Percentage, decimal>(
    percentage => percentage.Value,
    value => Percentage.Create(value));
