using System.Net;
using System.Net.Http.Json;
using WizPizza.Contracts;

namespace WizPizza.Api.Tests;

// Slice 6: a placed order can be read, changed and cancelled while it has not started, and the kitchen moves it on one step at a time.
public class OrderLifecycleEndpointTests : IClassFixture<WizPizzaApiFactory>
{
    private readonly WizPizzaApiFactory _factory;

    public OrderLifecycleEndpointTests(WizPizzaApiFactory factory) => _factory = factory;

    [Fact]
    public async Task An_unknown_order_is_not_found()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/orders/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_placed_order_can_be_read_with_its_lines_tip_and_version()
    {
        var client = _factory.CreateClient();
        var placed = await SubmitAsync(client);

        var order = await client.GetFromJsonAsync<OrderResponse>($"/orders/{placed.OrderId}");

        Assert.NotNull(order);
        Assert.Equal("Not Started", order.Status);
        Assert.Equal(1, order.Version);
        Assert.Equal(21.30m, order.Quote.Total);
        Assert.Equal(4, Assert.Single(order.Lines).Quantity);
    }

    [Fact]
    public async Task Changing_a_placed_order_reprices_it_and_moves_it_to_the_next_version()
    {
        var client = _factory.CreateClient();
        var placed = await SubmitAsync(client);

        var response = await client.PutAsJsonAsync(
            $"/orders/{placed.OrderId}",
            new UpdateOrderRequest(1, [new LineItemDto("small", 2, null)], null, null, 10.65m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await response.Content.ReadFromJsonAsync<OrderResponse>();
        Assert.Equal(2, order!.Version);
        Assert.Equal(10.65m, order.Quote.Total);
        Assert.Equal(2, Assert.Single(order.Lines).Quantity);
    }

    [Fact]
    public async Task A_change_based_on_an_old_version_is_refused_with_409()
    {
        var client = _factory.CreateClient();
        var placed = await SubmitAsync(client);
        await client.PutAsJsonAsync($"/orders/{placed.OrderId}", new UpdateOrderRequest(1, [new LineItemDto("small", 2, null)], null, null, 10.65m));

        var response = await client.PutAsJsonAsync(
            $"/orders/{placed.OrderId}",
            new UpdateOrderRequest(1, [new LineItemDto("small", 3, null)], null, null, 15.98m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var conflict = await response.Content.ReadFromJsonAsync<ConflictResponse>();
        Assert.Contains("The order changed since you loaded it. Reload it and try again.", conflict!.Errors);
    }

    [Fact]
    public async Task A_change_at_a_price_that_moved_is_refused_with_the_new_quote()
    {
        var client = _factory.CreateClient();
        var placed = await SubmitAsync(client);

        var response = await client.PutAsJsonAsync(
            $"/orders/{placed.OrderId}",
            new UpdateOrderRequest(1, [new LineItemDto("small", 2, null)], null, null, 99.00m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var conflict = await response.Content.ReadFromJsonAsync<ConflictResponse>();
        Assert.Contains("The price changed. Review the new total and send again.", conflict!.Errors);
        Assert.Equal(10.65m, conflict.Quote!.Total);
    }

    [Fact]
    public async Task An_order_that_has_started_cannot_be_changed()
    {
        var client = _factory.CreateClient();
        var placed = await SubmitAsync(client);
        await client.PostAsync($"/kitchen/orders/{placed.OrderId}/advance", null);

        var response = await client.PutAsJsonAsync(
            $"/orders/{placed.OrderId}",
            new UpdateOrderRequest(1, [new LineItemDto("small", 2, null)], null, null, 10.65m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var conflict = await response.Content.ReadFromJsonAsync<ConflictResponse>();
        Assert.Contains("Only orders that have not started can be changed.", conflict!.Errors);
    }

    [Fact]
    public async Task The_kitchen_moves_an_order_one_step_at_a_time_and_stops_at_delivered()
    {
        var client = _factory.CreateClient();
        var placed = await SubmitAsync(client);

        var started = await Advance(client, placed.OrderId);
        var ready = await Advance(client, placed.OrderId);
        var delivered = await Advance(client, placed.OrderId);

        Assert.Equal("Started", started.Status);
        Assert.Equal("Ready for Pickup", ready.Status);
        Assert.Equal("Delivered", delivered.Status);

        var refused = await client.PostAsync($"/kitchen/orders/{placed.OrderId}/advance", null);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var conflict = await refused.Content.ReadFromJsonAsync<ConflictResponse>();
        Assert.Contains("This order is Delivered and cannot be advanced.", conflict!.Errors);
    }

    [Fact]
    public async Task A_not_started_order_can_be_cancelled_and_cancelling_it_again_is_accepted()
    {
        var client = _factory.CreateClient();
        var placed = await SubmitAsync(client);

        var first = await client.PostAsync($"/orders/{placed.OrderId}/cancel", null);
        var second = await client.PostAsync($"/orders/{placed.OrderId}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var order = await second.Content.ReadFromJsonAsync<OrderResponse>();
        Assert.Equal("Cancelled", order!.Status);
    }

    [Fact]
    public async Task An_order_that_has_started_cannot_be_cancelled()
    {
        var client = _factory.CreateClient();
        var placed = await SubmitAsync(client);
        await Advance(client, placed.OrderId);

        var response = await client.PostAsync($"/orders/{placed.OrderId}/cancel", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var conflict = await response.Content.ReadFromJsonAsync<ConflictResponse>();
        Assert.Contains("Only orders that have not started can be cancelled.", conflict!.Errors);
    }

    [Fact]
    public async Task A_cancelled_order_cannot_be_advanced()
    {
        var client = _factory.CreateClient();
        var placed = await SubmitAsync(client);
        await client.PostAsync($"/orders/{placed.OrderId}/cancel", null);

        var response = await client.PostAsync($"/kitchen/orders/{placed.OrderId}/advance", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var conflict = await response.Content.ReadFromJsonAsync<ConflictResponse>();
        Assert.Contains("This order is Cancelled and cannot be advanced.", conflict!.Errors);
    }

    // Cancel and kitchen start arrive together. Exactly one of them must take effect, and the other must be refused.
    [Fact]
    public async Task A_cancel_racing_the_kitchen_start_leaves_exactly_one_change()
    {
        var client = _factory.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            var placed = await SubmitAsync(client);

            var cancelTask = client.PostAsync($"/orders/{placed.OrderId}/cancel", null);
            var advanceTask = client.PostAsync($"/kitchen/orders/{placed.OrderId}/advance", null);
            var cancel = await cancelTask;
            var advance = await advanceTask;

            var order = await client.GetFromJsonAsync<OrderResponse>($"/orders/{placed.OrderId}");
            Assert.Contains(order!.Status, new[] { "Cancelled", "Started" });
            Assert.Equal(order.Status == "Cancelled", cancel.StatusCode == HttpStatusCode.OK);
            Assert.Equal(order.Status == "Started", advance.StatusCode == HttpStatusCode.OK);
        }
    }

    private static async Task<OrderResponse> Advance(HttpClient client, string orderId)
    {
        var response = await client.PostAsync($"/kitchen/orders/{orderId}/advance", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
    }

    private static async Task<OrderResponse> SubmitAsync(HttpClient client)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, "/orders")
        {
            Content = JsonContent.Create(new SubmitOrderRequest([new LineItemDto("small", 4, null)], null, null, 21.30m)),
        };
        message.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var response = await client.SendAsync(message);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderResponse>())!;
    }
}
