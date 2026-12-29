using System.Net;
using System.Net.Http.Json;
using WizPizza.Contracts;

namespace WizPizza.Api.Tests;

// Slice 5: POST /orders places an order once per Idempotency-Key, and refuses an order whose price has changed.
public class OrderEndpointTests : IClassFixture<WizPizzaApiFactory>
{
    private readonly WizPizzaApiFactory _factory;

    public OrderEndpointTests(WizPizzaApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Submitting_creates_an_order_with_an_id_and_status_not_started()
    {
        var client = _factory.CreateClient();

        var response = await client.SendAsync(Submit(Guid.NewGuid().ToString(), FourSmallPlain(21.30m)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await response.Content.ReadFromJsonAsync<SubmitOrderResponse>();
        Assert.NotNull(order);
        Assert.False(string.IsNullOrWhiteSpace(order.OrderId));
        Assert.Equal("Not Started", order.Status);
        Assert.Equal(21.30m, order.Quote.Total);
    }

    [Fact]
    public async Task A_retry_with_the_same_key_returns_the_same_order()
    {
        var client = _factory.CreateClient();
        var key = Guid.NewGuid().ToString();
        var first = await (await client.SendAsync(Submit(key, FourSmallPlain(21.30m)))).Content.ReadFromJsonAsync<SubmitOrderResponse>();

        var retry = await client.SendAsync(Submit(key, FourSmallPlain(21.30m)));

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        var second = await retry.Content.ReadFromJsonAsync<SubmitOrderResponse>();
        Assert.Equal(first!.OrderId, second!.OrderId);
    }

    [Fact]
    public async Task A_key_reused_for_a_different_order_is_refused_with_409()
    {
        var client = _factory.CreateClient();
        var key = Guid.NewGuid().ToString();
        await client.SendAsync(Submit(key, FourSmallPlain(21.30m)));
        var different = new SubmitOrderRequest([new LineItemDto("large", 1, null)], null, null, 12.78m);

        var response = await client.SendAsync(Submit(key, different));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var conflict = await response.Content.ReadFromJsonAsync<ConflictResponse>();
        Assert.NotNull(conflict);
        Assert.Contains("Idempotency-Key was already used for a different order.", conflict.Errors);
    }

    [Fact]
    public async Task A_changed_price_is_refused_with_409_and_the_new_quote()
    {
        var client = _factory.CreateClient();

        var response = await client.SendAsync(Submit(Guid.NewGuid().ToString(), FourSmallPlain(99.00m)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var conflict = await response.Content.ReadFromJsonAsync<ConflictResponse>();
        Assert.NotNull(conflict);
        Assert.Contains("The price changed. Review the new total and send again.", conflict.Errors);
        Assert.Equal(21.30m, conflict.Quote!.Total);
    }

    [Fact]
    public async Task A_request_without_an_idempotency_key_is_refused_with_400()
    {
        var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync("/orders", FourSmallPlain(21.30m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Contains("Idempotency-Key header is required.", error!.Errors);
    }

    [Fact]
    public async Task An_order_with_no_pizzas_is_refused_with_400()
    {
        var client = _factory.CreateClient();
        var empty = new SubmitOrderRequest([], null, null, 0m);

        var response = await client.SendAsync(Submit(Guid.NewGuid().ToString(), empty));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Contains("An order needs at least one pizza before it can be sent.", error!.Errors);
    }

    [Fact]
    public async Task An_invalid_order_is_refused_with_400_and_the_pricing_message()
    {
        var client = _factory.CreateClient();
        var invalid = new SubmitOrderRequest([new LineItemDto("huge", 1, null)], null, null, 1m);

        var response = await client.SendAsync(Submit(Guid.NewGuid().ToString(), invalid));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Contains("Unknown size 'huge'.", error!.Errors);
    }

    private static SubmitOrderRequest FourSmallPlain(decimal expectedTotal) =>
        new([new LineItemDto("small", 4, null)], null, null, expectedTotal);

    private static HttpRequestMessage Submit(string key, SubmitOrderRequest body)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, "/orders") { Content = JsonContent.Create(body) };
        message.Headers.Add("Idempotency-Key", key);
        return message;
    }
}
