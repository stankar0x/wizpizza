using WizPizza.Domain;

namespace WizPizza.Domain.Tests;

// ADR-0005: one promo code per order; codes are data; a discount comes off before tax, and a tip is on the discounted bill.
public class PromoTests
{
    private static LineItem FourSmallPlain => new("small", 4, []);   // subtotal $20.00

    [Fact]
    public void ILOVEPIZZA_takes_ten_percent_off_before_tax()
    {
        // $20.00 - $2.00 = $18.00 taxable; tax $1.17; bill $19.17 (ADR-0004 worked example).
        var quote = OrderPricer.Quote(Menus.Standard, [FourSmallPlain], Tip.None, "ILOVEPIZZA");

        Assert.Equal(2.00m, quote.Discount);
        Assert.Equal(1.17m, quote.Tax);
        Assert.Equal(19.17m, quote.Total);
        Assert.Equal("ILOVEPIZZA", quote.PromoCode);
    }

    [Fact]
    public void SAVE5_takes_five_dollars_off_when_the_subtotal_is_over_twenty()
    {
        var fivePizzas = new LineItem("small", 5, []);   // $25.00

        var quote = OrderPricer.Quote(Menus.Standard, [fivePizzas], Tip.None, "SAVE5");

        Assert.Equal(5.00m, quote.Discount);
        Assert.Equal(1.30m, quote.Tax);
        Assert.Equal(21.30m, quote.Total);
    }

    [Fact]
    public void SAVE5_does_not_apply_at_exactly_twenty_dollars_and_says_why()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [FourSmallPlain], Tip.None, "SAVE5");

        Assert.Equal(0m, quote.Discount);
        Assert.Null(quote.PromoCode);
        Assert.Equal("SAVE5 is not applied: the order must be over $20.00 before tax.", quote.PromoNotice);
    }

    [Fact]
    public void SAVE5_applies_just_above_twenty_dollars()
    {
        var menu = Menus.Standard with { Sizes = [new Size("tiny", "Tiny", 20.01m)] };

        var quote = OrderPricer.Quote(menu, [new LineItem("tiny", 1, [])], Tip.None, "SAVE5");

        Assert.Equal(5.00m, quote.Discount);
    }

    [Fact]
    public void Codes_are_matched_ignoring_case_and_surrounding_spaces()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [new LineItem("small", 5, [])], Tip.None, "  save5 ");

        Assert.Equal("SAVE5", quote.PromoCode);
        Assert.Equal(5.00m, quote.Discount);
    }

    [Fact]
    public void An_unknown_promo_code_is_rejected_with_a_clear_message()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [FourSmallPlain], Tip.None, "FREEPIZZA"));

        Assert.Contains("Unknown promo code 'FREEPIZZA'.", error.Errors);
    }

    [Fact]
    public void A_percentage_tip_is_taken_from_the_bill_after_the_discount()
    {
        // Bill $19.17; 15% is $2.8755, which rounds to $2.88; total $22.05.
        var quote = OrderPricer.Quote(Menus.Standard, [FourSmallPlain], new Tip(TipKind.Percent, 15m), "ILOVEPIZZA");

        Assert.Equal(2.88m, quote.TipAmount);
        Assert.Equal(22.05m, quote.Total);
    }

    [Fact]
    public void A_new_promo_code_is_added_as_data_alone()
    {
        var menu = Menus.Standard with
        {
            Promos = [.. Menus.Standard.Promos, new Promo("HALFOFF", PromoKind.PercentOff, 50m, null)],
        };

        var quote = OrderPricer.Quote(menu, [FourSmallPlain], Tip.None, "HALFOFF");

        Assert.Equal(10.00m, quote.Discount);
    }

    [Fact]
    public void Without_a_promo_there_is_no_discount_and_no_notice()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [FourSmallPlain]);

        Assert.Equal(0m, quote.Discount);
        Assert.Null(quote.PromoCode);
        Assert.Null(quote.PromoNotice);
    }
}
