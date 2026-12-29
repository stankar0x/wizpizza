using System.Text.Json;

namespace WizPizza.Cli.Tests;

// Slice 5 CLI action: send places the order once. A retry after a timeout reuses the same key, so it cannot duplicate.
public class SendOrderTests
{
    [Fact]
    public async Task Send_places_the_order_and_prints_its_number()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\nquit\n");

        var post = Assert.Single(service.OrderPosts);
        Assert.Contains("\"expectedTotal\":1.00", post.Body);
        Assert.Contains("Order sent. Your order number is ", output);
    }

    [Fact]
    public async Task A_retry_after_a_timeout_reuses_the_same_key_so_no_second_order_is_made()
    {
        var service = new OrderBuilderTests.FakeOrderService { FailNextOrderPost = true };

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\nsend\nquit\n");

        Assert.Equal(2, service.OrderPosts.Count);
        Assert.Equal(service.OrderPosts[0].Key, service.OrderPosts[1].Key);
        Assert.Contains("Cannot reach the order service", output);
        Assert.Contains("Order sent. Your order number is ", output);
    }

    [Fact]
    public async Task An_empty_order_is_not_sent()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "send\nquit\n");

        Assert.Empty(service.OrderPosts);
        Assert.Contains("Your order is empty.", output);
    }

    [Fact]
    public async Task A_changed_price_is_shown_and_the_next_send_confirms_the_new_total_with_the_same_key()
    {
        var service = new OrderBuilderTests.FakeOrderService { ChangedTotalOnce = 2.00m };

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\nsend\nquit\n");

        Assert.Equal(2, service.OrderPosts.Count);
        Assert.Equal(service.OrderPosts[0].Key, service.OrderPosts[1].Key);
        Assert.Contains("\"expectedTotal\":2.00", service.OrderPosts[1].Body);
        Assert.Contains("The price changed.", output);
        Assert.Contains("Total: $2.00", output);
        Assert.Contains("Order sent. Your order number is ", output);
    }

    [Fact]
    public async Task A_sent_order_cannot_be_changed_yet()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\nadd 1 large\nquit\n");

        Assert.Single(service.OrderPosts);
        Assert.Contains("already been sent", output);
    }
}
