using System.Text.Json;
using WizPizza.Cli.Tests;

namespace WizPizza.Cli.Tests;

// Slice 4 CLI action: promo <code> | promo none. One promo per order; the service decides whether a code is valid.
public class PromoCommandTests
{
    [Fact]
    public async Task The_promo_code_is_sent_in_upper_case()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        await OrderBuilderTests.RunAsync(service, "add 1 small\npromo save5\nquit\n");

        Assert.Equal("SAVE5", PromoOf(service.QuoteBodies.Last()));
    }

    [Fact]
    public async Task Promo_none_removes_the_promo()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        await OrderBuilderTests.RunAsync(service, "add 1 small\npromo save5\npromo none\nquit\n");

        Assert.Null(PromoOf(service.QuoteBodies.Last()));
    }

    [Fact]
    public async Task A_second_promo_is_refused_until_the_first_is_removed()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\npromo save5\npromo ilovepizza\nquit\n");

        Assert.Equal(2, service.QuoteBodies.Count);
        Assert.Contains("Only one promo code per order. Remove SAVE5 with 'promo none' first.", output);
    }

    [Fact]
    public async Task A_promo_set_on_an_empty_order_waits_for_pizzas()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "promo save5\nquit\n");

        Assert.Empty(service.QuoteBodies);
        Assert.Contains("Promo SAVE5 set. Add pizzas to see the total.", output);
    }

    [Fact]
    public async Task The_discount_is_shown_when_a_promo_applies()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\npromo save5\nquit\n");

        Assert.Contains("Discount (SAVE5): -$5.00", output);
    }

    [Fact]
    public async Task A_promo_the_service_refuses_is_reported_and_the_previous_state_is_kept()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\npromo freepizza\nshow\nquit\n");

        Assert.Contains("Unknown promo code 'FREEPIZZA'.", output);
        Assert.Null(PromoOf(service.QuoteBodies.Last()));
    }

    private static string? PromoOf(string body)
    {
        var root = JsonDocument.Parse(body).RootElement;
        return root.TryGetProperty("promoCode", out var promo) && promo.ValueKind == JsonValueKind.String
            ? promo.GetString()
            : null;
    }
}
