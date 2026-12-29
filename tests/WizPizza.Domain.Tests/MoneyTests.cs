using System.Globalization;
using WizPizza.Domain;

namespace WizPizza.Domain.Tests;

// ADR-0003: amounts round to cents once, half-up.
public class MoneyTests
{
    [Theory]
    [InlineData("0.004", "0.00")]
    [InlineData("0.005", "0.01")]
    [InlineData("0.015", "0.02")]
    [InlineData("1.005", "1.01")]
    [InlineData("2.675", "2.68")]
    [InlineData("2.5", "2.50")]
    public void Amounts_round_to_cents_half_up(string amount, string expected)
    {
        var rounded = Money.Round(decimal.Parse(amount, CultureInfo.InvariantCulture));

        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), rounded);
    }
}
