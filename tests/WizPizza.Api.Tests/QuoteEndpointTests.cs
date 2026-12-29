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

    [Fact]
    public async Task Four_small_pizzas_with_a_fifteen_percent_tip_add_tax_and_tip()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("small", 4, null)], new TipDto("percent", 15m));

        var quote = await PostForQuoteAsync(client, request);

        Assert.Equal(20.00m, quote.Subtotal);
        Assert.Equal(1.30m, quote.Tax);
        Assert.Equal(3.20m, quote.Tip);
        Assert.Equal(24.50m, quote.Total);
    }

    [Fact]
    public async Task A_dollar_tip_is_added_as_entered()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("small", 4, null)], new TipDto("dollars", 2.50m));

        var quote = await PostForQuoteAsync(client, request);

        Assert.Equal(23.80m, quote.Total);
    }

    [Fact]
    public async Task A_tip_percentage_above_one_hundred_is_refused_with_a_400_and_a_message()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("small", 1, null)], new TipDto("percent", 150m));

        var response = await client.PostAsJsonAsync("/quotes", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.NotNull(error);
        Assert.Contains("Tip percentage cannot be more than 100.", error.Errors);
    }

    [Fact]
    public async Task An_unknown_tip_type_is_refused_with_a_400_and_a_message()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("small", 1, null)], new TipDto("generous", 5m));

        var response = await client.PostAsJsonAsync("/quotes", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.NotNull(error);
        Assert.Contains("Tip type must be dollars, percent or none.", error.Errors);
    }

    [Fact]
    public async Task ILOVEPIZZA_takes_ten_percent_off_before_tax()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("small", 4, null)], null, "ILOVEPIZZA");

        var quote = await PostForQuoteAsync(client, request);

        Assert.Equal(2.00m, quote.Discount);
        Assert.Equal(1.17m, quote.Tax);
        Assert.Equal(19.17m, quote.Total);
        Assert.Equal("ILOVEPIZZA", quote.PromoCode);
    }

    [Fact]
    public async Task SAVE5_below_twenty_dollars_is_accepted_with_a_notice_and_no_discount()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("small", 1, null)], null, "SAVE5");

        var quote = await PostForQuoteAsync(client, request);

        Assert.Equal(0m, quote.Discount);
        Assert.Null(quote.PromoCode);
        Assert.Equal("SAVE5 is not applied: the order must be over $20.00 before tax.", quote.PromoNotice);
    }

    [Fact]
    public async Task An_unknown_promo_code_is_refused_with_a_400_and_a_message()
    {
        var client = _factory.CreateClient();
        var request = new QuoteRequest([new LineItemDto("small", 1, null)], null, "FREEPIZZA");

        var response = await client.PostAsJsonAsync("/quotes", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.NotNull(error);
        Assert.Contains("Unknown promo code 'FREEPIZZA'.", error.Errors);
    }

    private static async Task<QuoteResponse> PostForQuoteAsync(HttpClient client, QuoteRequest request)
    {
        var response = await client.PostAsJsonAsync("/quotes", request);
        response.EnsureSuccessStatusCode();
        var quote = await response.Content.ReadFromJsonAsync<QuoteResponse>();
        return quote ?? throw new InvalidOperationException("Empty quote response.");
    }
}
