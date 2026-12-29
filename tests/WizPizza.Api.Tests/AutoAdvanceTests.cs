using System.Net;
using System.Net.Http.Json;
using WizPizza.Contracts;

namespace WizPizza.Api.Tests;

// Slice 7: the timer is off unless the start flag is given (ADR-0009).
public class AutoAdvanceOffTests : IClassFixture<WizPizzaApiFactory>
{
    private readonly WizPizzaApiFactory _factory;

    public AutoAdvanceOffTests(WizPizzaApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Without_the_flag_an_order_stays_where_it_was_placed()
    {
        var client = _factory.CreateClient();
        var placed = await AutoAdvanceTestSupport.SubmitAsync(client);

        await Task.Delay(TimeSpan.FromMilliseconds(600));

        var order = await client.GetFromJsonAsync<OrderResponse>($"/orders/{placed.OrderId}");
        Assert.Equal("Not Started", order!.Status);
    }
}

// Slice 7: with --auto-advance, the timer moves open orders along, one step per tick, through the same rules as the kitchen endpoint.
public class AutoAdvanceOnTests : IAsyncLifetime
{
    private readonly WizPizzaApiFactory _factory = WizPizzaApiFactory.WithAutoAdvance("100ms");

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task An_open_order_moves_on_without_anyone_calling_the_kitchen()
    {
        var client = _factory.CreateClient();
        var placed = await AutoAdvanceTestSupport.SubmitAsync(client);

        var order = await AutoAdvanceTestSupport.WaitForStatusAsync(client, placed.OrderId, "Started");

        Assert.Equal("Started", order.Status);
    }

    [Fact]
    public async Task The_timer_takes_an_order_to_delivered_and_then_leaves_it_alone()
    {
        var client = _factory.CreateClient();
        var placed = await AutoAdvanceTestSupport.SubmitAsync(client);

        var delivered = await AutoAdvanceTestSupport.WaitForStatusAsync(client, placed.OrderId, "Delivered");
        await Task.Delay(TimeSpan.FromMilliseconds(400));

        var later = await client.GetFromJsonAsync<OrderResponse>($"/orders/{placed.OrderId}");
        Assert.Equal("Delivered", later!.Status);
        Assert.Equal(delivered.Version, later.Version);
    }

    [Fact]
    public async Task A_cancelled_order_is_not_advanced_by_the_timer()
    {
        var client = _factory.CreateClient();
        var placed = await AutoAdvanceTestSupport.SubmitAsync(client);
        var cancel = await client.PostAsync($"/orders/{placed.OrderId}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        await Task.Delay(TimeSpan.FromMilliseconds(600));

        var order = await client.GetFromJsonAsync<OrderResponse>($"/orders/{placed.OrderId}");
        Assert.Equal("Cancelled", order!.Status);
    }
}

internal static class AutoAdvanceTestSupport
{
    public static async Task<OrderResponse> SubmitAsync(HttpClient client)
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

    public static async Task<OrderResponse> WaitForStatusAsync(HttpClient client, string orderId, string status)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            var order = await client.GetFromJsonAsync<OrderResponse>($"/orders/{orderId}");
            if (order!.Status == status || DateTime.UtcNow > deadline)
            {
                Assert.Equal(status, order.Status);
                return order;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }
    }
}
