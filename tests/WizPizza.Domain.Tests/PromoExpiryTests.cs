using WizPizza.Domain;

namespace WizPizza.Domain.Tests;

// ADR-0013: a disabled (expired) promo code is refused with a clear message; the order is not priced with it.
public class PromoExpiryTests
{
    private static LineItem FourSmallPlain => new("small", 4, []);   // subtotal $20.00

    private static Menu WithPromoActive(string code, bool active) => Menus.Standard with
    {
        Promos = Menus.Standard.Promos.Select(p => p.Code == code ? p with { Active = active } : p).ToList(),
    };

    [Fact]
    public void An_expired_promo_is_refused_with_a_clear_message()
    {
        var menu = WithPromoActive("ILOVEPIZZA", active: false);

        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(menu, [FourSmallPlain], Tip.None, "ILOVEPIZZA"));

        Assert.Contains("Promo code ILOVEPIZZA has expired.", error.Errors);
    }

    [Fact]
    public void An_active_promo_is_still_applied()
    {
        var menu = WithPromoActive("ILOVEPIZZA", active: true);

        var quote = OrderPricer.Quote(menu, [FourSmallPlain], Tip.None, "ILOVEPIZZA");

        Assert.Equal(2.00m, quote.Discount);
    }

    [Fact]
    public void A_promo_is_active_unless_it_says_otherwise()
    {
        var promo = new Promo("SAVE5", PromoKind.AmountOffOverSubtotal, 5m, 20m);

        Assert.True(promo.Active);
    }

    [Fact]
    public void An_expired_promo_does_not_change_an_order_without_a_promo()
    {
        var menu = WithPromoActive("ILOVEPIZZA", active: false);

        var quote = OrderPricer.Quote(menu, [FourSmallPlain], Tip.None, null);

        Assert.Equal(0m, quote.Discount);
        Assert.Equal(20.00m, quote.Subtotal);
    }
}
