namespace WizPizza.Cli.Tests;

// Slice 6 CLI actions: status, edit, save, cancel and kitchen advance. The service is faked, as in the other CLI tests.
public class OrderLifecycleCommandTests
{
    [Fact]
    public async Task Status_shows_the_order_status()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\nstatus ORD-1\nquit\n");

        Assert.Contains("Order ORD-1 is Not Started.", output);
    }

    [Fact]
    public async Task Edit_loads_the_placed_order_and_save_sends_the_change_with_its_version()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\nedit ORD-1\nadd 1 large\nsave\nquit\n");

        var update = Assert.Single(service.OrderUpdates);
        Assert.Equal("ORD-1", update.Id);
        Assert.Contains("\"version\":1", update.Body);
        Assert.Contains("\"size\":\"large\"", update.Body);
        Assert.Contains("\"expectedTotal\":2.00", update.Body);
        Assert.Contains("Order ORD-1 saved.", output);
    }

    [Fact]
    public async Task A_price_change_on_save_is_shown_and_the_next_save_confirms_the_new_total()
    {
        var service = new OrderBuilderTests.FakeOrderService { ChangedUpdateTotalOnce = 3.00m };

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\nedit ORD-1\nadd 1 large\nsave\nsave\nquit\n");

        Assert.Equal(2, service.OrderUpdates.Count);
        Assert.Contains("\"expectedTotal\":3.00", service.OrderUpdates[1].Body);
        Assert.Contains("The price changed.", output);
        Assert.Contains("Order ORD-1 saved.", output);
    }

    [Fact]
    public async Task Save_without_a_placed_order_being_edited_sends_nothing()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsave\nquit\n");

        Assert.Empty(service.OrderUpdates);
        Assert.Contains("Nothing to save. Use edit <id> to change a placed order.", output);
    }

    [Fact]
    public async Task A_sent_order_points_to_edit_when_it_is_changed()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\nadd 1 large\nquit\n");

        Assert.Contains("Use 'edit ORD-1' to change it.", output);
    }

    [Fact]
    public async Task Cancel_cancels_the_placed_order()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\ncancel ORD-1\nquit\n");

        Assert.Equal("ORD-1", Assert.Single(service.Cancels));
        Assert.Contains("Order ORD-1 is cancelled.", output);
    }

    [Fact]
    public async Task A_refused_cancel_says_why()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\nkitchen advance ORD-1\ncancel ORD-1\nquit\n");

        Assert.Contains("Only orders that have not started can be cancelled.", output);
    }

    [Fact]
    public async Task Kitchen_advance_moves_the_order_on_and_says_so()
    {
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await OrderBuilderTests.RunAsync(service, "add 1 small\nsend\nkitchen advance ORD-1\nquit\n");

        Assert.Contains("Order ORD-1 is now Started.", output);
    }
}
