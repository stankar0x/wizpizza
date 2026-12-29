using WizPizza.Domain;

namespace WizPizza.Domain.Tests;

// ADR-0004: tax on the subtotal, a tip on the bill (after tax, not taxed itself), each amount rounded half-up once.
public class TaxAndTipTests
{
    // Four small plain pizzas: subtotal $20.00, tax $1.30, bill $21.30.
    private static readonly LineItem FourSmallPlain = new("small", 4, []);

    [Fact]
    public void Tax_is_six_and_a_half_percent_of_the_subtotal()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [FourSmallPlain]);

        Assert.Equal(20.00m, quote.Subtotal);
        Assert.Equal(1.30m, quote.Tax);
        Assert.Equal(0m, quote.TipAmount);
        Assert.Equal(21.30m, quote.Total);
    }

    [Fact]
    public void A_percentage_tip_is_taken_from_the_bill_including_tax_and_rounds_half_up()
    {
        // 15% of $21.30 = $3.195, which rounds half-up to $3.20.
        var quote = OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(TipKind.Percent, 15m));

        Assert.Equal(3.20m, quote.TipAmount);
        Assert.Equal(24.50m, quote.Total);
    }

    [Fact]
    public void A_dollar_tip_is_added_as_entered()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(TipKind.Dollars, 2.50m));

        Assert.Equal(2.50m, quote.TipAmount);
        Assert.Equal(23.80m, quote.Total);
    }

    [Fact]
    public void The_tip_is_not_taxed()
    {
        var withoutTip = OrderPricer.Quote(Menus.Standard, [FourSmallPlain]);
        var withTip = OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(TipKind.Dollars, 2.50m));

        Assert.Equal(withoutTip.Tax, withTip.Tax);
    }

    [Theory]
    [InlineData(TipKind.None, 0)]
    [InlineData(TipKind.Dollars, 2.50)]
    [InlineData(TipKind.Dollars, 0)]
    [InlineData(TipKind.Percent, 15)]
    [InlineData(TipKind.Percent, 100)]
    public void The_total_is_always_subtotal_plus_tax_plus_tip(TipKind kind, double amount)
    {
        var quote = OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(kind, (decimal)amount));

        Assert.Equal(quote.Subtotal + quote.Tax + quote.TipAmount, quote.Total);
    }

    [Fact]
    public void The_tax_rate_comes_from_the_menu_data()
    {
        var menu = Menus.Standard with { TaxRatePercent = 10m };

        var quote = OrderPricer.Quote(menu, [FourSmallPlain]);

        Assert.Equal(2.00m, quote.Tax);
    }

    [Fact]
    public void Tax_on_a_fraction_of_a_cent_rounds_half_up()
    {
        // Small pepperoni is $5.40; 6.5% of $5.40 is $0.351, which rounds to $0.35.
        var quote = OrderPricer.Quote(Menus.Standard, [new LineItem("small", 1, [new ToppingChoice("pepperoni", false)])]);

        Assert.Equal(0.35m, quote.Tax);
    }

    [Fact]
    public void A_dollar_tip_of_exactly_five_hundred_is_allowed()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(TipKind.Dollars, 500m));

        Assert.Equal(500m, quote.TipAmount);
    }

    [Fact]
    public void A_dollar_tip_above_five_hundred_is_rejected()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(TipKind.Dollars, 500.01m)));

        Assert.Contains("Tip cannot be more than $500.00.", error.Errors);
    }

    [Fact]
    public void A_negative_tip_is_rejected()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(TipKind.Dollars, -1m)));

        Assert.Contains("Tip cannot be negative.", error.Errors);
    }

    [Fact]
    public void A_tip_with_more_than_two_decimal_places_is_rejected()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(TipKind.Dollars, 2.505m)));

        Assert.Contains("Tip must have at most 2 decimal places.", error.Errors);
    }

    [Fact]
    public void A_percentage_tip_of_exactly_one_hundred_is_allowed()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(TipKind.Percent, 100m));

        Assert.Equal(21.30m, quote.TipAmount);
    }

    [Fact]
    public void A_percentage_tip_above_one_hundred_is_rejected()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(TipKind.Percent, 101m)));

        Assert.Contains("Tip percentage cannot be more than 100.", error.Errors);
    }
}
