using WizPizza.Domain;

namespace WizPizza.Domain.Tests;

// Pricing and order rules (ADR-0002, 0003, 0004, 0006). Every amount is checked against worked examples.
public class OrderPricerTests
{
    [Fact]
    public void A_small_pepperoni_is_five_dollars_plus_eight_percent_of_the_base_price()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [Line("small", 1, Plain("pepperoni"))]);

        Assert.Equal(5.40m, quote.Subtotal);
        Assert.Equal("1 x Small pizza: Pepperoni", quote.Lines[0].Description);
    }

    [Fact]
    public void A_double_is_charged_twice_the_topping_price_and_shown_as_one_topping()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [Line("large", 1, Doubled("pepperoni"))]);

        Assert.Equal(13.92m, quote.Subtotal);
        Assert.Equal("1 x Large pizza: Double Pepperoni", quote.Lines[0].Description);
    }

    [Fact]
    public void Premium_toppings_use_their_own_eleven_percent_rate()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [Line("medium", 1, Doubled("bacon"))]);

        // $7.00 + 2 x (11% of $7.00 = $0.77)
        Assert.Equal(8.54m, quote.Subtotal);
    }

    [Fact]
    public void A_plain_pizza_costs_the_base_price()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [Line("large", 1)]);

        Assert.Equal(12.00m, quote.Subtotal);
        Assert.Equal("1 x Large pizza: plain", quote.Lines[0].Description);
    }

    [Fact]
    public void Quantity_multiplies_the_line_and_is_described()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [Line("small", 2, Plain("pepperoni"))]);

        Assert.Equal(10.80m, quote.Subtotal);
        Assert.Equal("2 x Small pizza: Pepperoni", quote.Lines[0].Description);
    }

    [Fact]
    public void The_subtotal_is_the_sum_of_the_shown_line_totals()
    {
        var quote = OrderPricer.Quote(Menus.Standard,
        [
            Line("small", 1, Plain("pepperoni")),          // 5.40
            Line("large", 2, Doubled("pepperoni")),         // 2 x 13.92
        ]);

        Assert.Equal(quote.Lines.Sum(l => l.LineTotal), quote.Subtotal);
        Assert.Equal(33.24m, quote.Subtotal);
    }

    [Fact]
    public void An_empty_order_costs_nothing()
    {
        var quote = OrderPricer.Quote(Menus.Standard, []);

        Assert.Equal(0m, quote.Subtotal);
        Assert.Empty(quote.Lines);
    }

    [Fact]
    public void A_new_size_and_category_and_topping_are_priced_from_data_alone()
    {
        // Adding a size, a category and a topping is data only (ADR-0007). No pricing code changes.
        var menu = Menus.Standard with
        {
            Sizes = [.. Menus.Standard.Sizes, new Size("jumbo", "Jumbo", 15m)],
            ToppingCategories = [.. Menus.Standard.ToppingCategories, new ToppingCategory("deluxe", "Deluxe", 15m)],
            Toppings = [.. Menus.Standard.Toppings, new Topping("truffle", "Truffle", "deluxe", false)],
        };

        var quote = OrderPricer.Quote(menu, [Line("jumbo", 1, Plain("truffle"))]);

        // $15.00 + 15% of $15.00 = $2.25
        Assert.Equal(17.25m, quote.Subtotal);
    }

    [Fact]
    public void An_unknown_size_is_rejected_with_a_clear_message()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [Line("huge", 1)]));

        Assert.Contains("Unknown size 'huge'.", error.Errors);
    }

    [Fact]
    public void An_unknown_topping_is_rejected_with_a_clear_message()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [Line("small", 1, Plain("kiwi"))]));

        Assert.Contains("Unknown topping 'kiwi'.", error.Errors);
    }

    [Fact]
    public void Doubling_a_topping_that_cannot_be_doubled_is_rejected()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [Line("small", 1, Doubled("onions"))]));

        Assert.Contains("Onions cannot be doubled.", error.Errors);
    }

    [Fact]
    public void Listing_the_same_topping_twice_is_rejected_and_points_to_double()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [Line("small", 1, Plain("pepperoni"), Plain("pepperoni"))]));

        Assert.Contains("Pepperoni is listed twice; ask for it as Double instead.", error.Errors);
    }

    [Fact]
    public void A_quantity_below_one_is_rejected()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [Line("small", 0)]));

        Assert.Contains("Quantity must be at least 1.", error.Errors);
    }

    [Fact]
    public void More_than_fifty_pizzas_in_one_order_is_rejected_across_all_lines()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [Line("small", 30), Line("large", 21)]));

        Assert.Contains("An order can have at most 50 pizzas; this order has 51.", error.Errors);
    }

    [Fact]
    public void Exactly_fifty_pizzas_is_allowed()
    {
        var quote = OrderPricer.Quote(Menus.Standard, [Line("small", 30), Line("large", 20)]);

        Assert.Equal(2, quote.Lines.Count);
    }

    [Fact]
    public void A_pizza_with_more_than_twenty_topping_portions_is_rejected()
    {
        var menu = MenuWithDoublableToppings(11);
        var toppings = Enumerable.Range(1, 11).Select(i => Doubled($"t{i}")).ToArray();

        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(menu, [Line("small", 1, toppings)]));

        Assert.Contains("A pizza can have at most 20 topping portions; this one has 22.", error.Errors);
    }

    [Fact]
    public void A_pizza_with_exactly_twenty_topping_portions_is_allowed()
    {
        var menu = MenuWithDoublableToppings(11);
        var toppings = Enumerable.Range(1, 10).Select(i => Doubled($"t{i}")).ToArray();

        var quote = OrderPricer.Quote(menu, [Line("small", 1, toppings)]);

        Assert.Single(quote.Lines);
    }

    [Fact]
    public void Several_problems_are_reported_together()
    {
        var error = Assert.Throws<InvalidOrderException>(() =>
            OrderPricer.Quote(Menus.Standard, [Line("huge", 0), Line("small", 1, Doubled("onions"))]));

        Assert.Contains("Unknown size 'huge'.", error.Errors);
        Assert.Contains("Quantity must be at least 1.", error.Errors);
        Assert.Contains("Onions cannot be doubled.", error.Errors);
    }

    // --- helpers ---

    private static LineItem Line(string size, int quantity, params ToppingChoice[] toppings) =>
        new(size, quantity, toppings);

    private static ToppingChoice Plain(string code) => new(code, false);

    private static ToppingChoice Doubled(string code) => new(code, true);

    private static Menu MenuWithDoublableToppings(int count)
    {
        var toppings = Enumerable.Range(1, count).Select(i => new Topping($"t{i}", $"T{i}", "basic", true)).ToList();
        return Menus.Standard with { Toppings = toppings };
    }
}
