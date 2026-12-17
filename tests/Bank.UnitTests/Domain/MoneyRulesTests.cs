using System.Globalization;
using Bank.Domain.Common;

namespace Bank.UnitTests.Domain;

public class MoneyRulesTests
{
    [Theory]
    [InlineData("0.01")]
    [InlineData("1")]
    [InlineData("1500.00")]
    [InlineData("10000.5")]
    public void Accepts_positive_amounts_with_at_most_two_decimals(string value) =>
        Assert.True(MoneyRules.IsValidTransferAmount(decimal.Parse(value, CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("0.001")]
    [InlineData("10.005")] // E8: never rounded
    public void Rejects_zero_negative_and_extra_decimals(string value) =>
        Assert.False(MoneyRules.IsValidTransferAmount(decimal.Parse(value, CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("ILS", true)]
    [InlineData("USD", true)]
    [InlineData("ils", false)]
    [InlineData("IL", false)]
    [InlineData("ILS1", false)]
    [InlineData(null, false)]
    public void Validates_currency_codes(string? currency, bool expected) =>
        Assert.Equal(expected, MoneyRules.IsValidCurrency(currency));
}
