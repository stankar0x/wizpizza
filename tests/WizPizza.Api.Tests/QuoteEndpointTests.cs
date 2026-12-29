using System.Net;
using System.Net.Http.Json;
using WizPizza.Contracts;

namespace WizPizza.Api.Tests;

// Slice 2: POST /quotes prices an order from the seed menu and rejects invalid orders with clear messages.
public class QuoteEndpointTests : IClassFixture<WizPizzaApiFactory>
{
    private readonly WizPizzaApiFactory _factory;

    public QuoteEndpointTests(WizPizzaApiFactory factory) => _factory = factory;

    [Fact]
    public async Task A_small_pepperoni_quotes_at_five_forty()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("small", 1, [new ToppingChoiceDto("pepperoni", false)])]);

        var response = await client.PostAsJsonAsync("/quotes", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var quote = await response.Content.ReadFromJsonAsync<QuoteResponse>();
        Assert.NotNull(quote);
        Assert.Equal(5.40m, quote.Subtotal);
        Assert.Equal("1 x Small pizza: Pepperoni", quote.Lines[0].Description);
        Assert.Equal(5.40m, quote.Lines[0].LineTotal);
    }

    [Fact]
    public async Task A_large_double_pepperoni_quotes_at_thirteen_ninety_two()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("large", 1, [new ToppingChoiceDto("pepperoni", true)])]);

        var quote = await PostForQuoteAsync(client, request);

        Assert.Equal(13.92m, quote.Subtotal);
        Assert.Equal("1 x Large pizza: Double Pepperoni", quote.Lines[0].Description);
    }

    [Fact]
    public async Task A_plain_pizza_is_described_as_plain()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("large", 1, null)]);

        var quote = await PostForQuoteAsync(client, request);

        Assert.Equal(12.00m, quote.Subtotal);
        Assert.Equal("1 x Large pizza: plain", quote.Lines[0].Description);
    }

    [Fact]
    public async Task An_empty_order_quotes_zero()
    {
        var client = _factory.CreateClient();

        var quote = await PostForQuoteAsync(client, new QuoteRequest([]));

        Assert.Equal(0m, quote.Subtotal);
        Assert.Empty(quote.Lines);
    }

    [Fact]
    public async Task An_unknown_size_is_refused_with_a_400_and_a_message()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("huge", 1, null)]);

        var response = await client.PostAsJsonAsync("/quotes", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.NotNull(error);
        Assert.Contains("Unknown size 'huge'.", error.Errors);
    }

    [Fact]
    public async Task Doubling_onions_is_refused_with_a_400_and_a_message()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("small", 1, [new ToppingChoiceDto("onions", true)])]);

        var response = await client.PostAsJsonAsync("/quotes", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.NotNull(error);
        Assert.Contains("Onions cannot be doubled.", error.Errors);
    }

    private static async Task<QuoteResponse> PostForQuoteAsync(HttpClient client, QuoteRequest request)
    {
        var response = await client.PostAsJsonAsync("/quotes", request);
        response.EnsureSuccessStatusCode();
        var quote = await response.Content.ReadFromJsonAsync<QuoteResponse>();
        return quote ?? throw new InvalidOperationException("Empty quote response.");
    }
}
