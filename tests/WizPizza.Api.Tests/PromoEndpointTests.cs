using System.Net;
using System.Net.Http.Json;
using WizPizza.Contracts;

namespace WizPizza.Api.Tests;

// ADR-0013: promo codes can be listed, disabled (expired) and enabled again. A disabled code is refused by quotes.
public class PromoEndpointTests
{
    private static LineItemDto FourSmallPlain => new("small", 4, []);   // subtotal $20.00

    [Fact]
    public async Task Get_promos_lists_each_code_with_its_active_flag()
    {
        await using var factory = WizPizzaApiFactory.WithSeed(RepositoryPaths.MenuSeed);
        var client = factory.CreateClient();

        var promos = await client.GetFromJsonAsync<List<PromoStatusDto>>("/promos");

        Assert.NotNull(promos);
        Assert.Contains(promos, p => p.Code == "ILOVEPIZZA" && p.Active);
        Assert.Contains(promos, p => p.Code == "SAVE5" && p.Active);
    }

    [Fact]
    public async Task Disabling_a_promo_shows_it_as_inactive_and_refuses_it_in_a_quote()
    {
        await using var factory = WizPizzaApiFactory.WithSeed(RepositoryPaths.MenuSeed);
        var client = factory.CreateClient();

        var put = await client.PutAsJsonAsync("/promos/SAVE5", new SetPromoRequest(false));

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var status = await put.Content.ReadFromJsonAsync<PromoStatusDto>();
        Assert.Equal(new PromoStatusDto("SAVE5", false), status);

        var list = await client.GetFromJsonAsync<List<PromoStatusDto>>("/promos");
        Assert.Contains(list!, p => p.Code == "SAVE5" && !p.Active);

        var quote = await client.PostAsJsonAsync("/quotes", new QuoteRequest([FourSmallPlain], null, "SAVE5"));
        Assert.Equal(HttpStatusCode.BadRequest, quote.StatusCode);
        var error = await quote.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Contains("Promo code SAVE5 has expired.", error!.Errors);
    }

    [Fact]
    public async Task Enabling_a_disabled_promo_applies_it_again()
    {
        await using var factory = WizPizzaApiFactory.WithSeed(RepositoryPaths.MenuSeed);
        var client = factory.CreateClient();
        await client.PutAsJsonAsync("/promos/ILOVEPIZZA", new SetPromoRequest(false));

        var put = await client.PutAsJsonAsync("/promos/ILOVEPIZZA", new SetPromoRequest(true));
        var quote = await client.PostAsJsonAsync("/quotes", new QuoteRequest([FourSmallPlain], null, "ILOVEPIZZA"));

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(HttpStatusCode.OK, quote.StatusCode);
        var body = await quote.Content.ReadFromJsonAsync<QuoteResponse>();
        Assert.Equal(2.00m, body!.Discount);
    }

    [Fact]
    public async Task A_code_disabled_in_the_seed_is_listed_as_expired_and_refused()
    {
        await using var factory = WizPizzaApiFactory.WithSeed(RepositoryPaths.MenuSeed);
        var client = factory.CreateClient();

        var promos = await client.GetFromJsonAsync<List<PromoStatusDto>>("/promos");
        var quote = await client.PostAsJsonAsync("/quotes", new QuoteRequest([FourSmallPlain], null, "SUMMER20"));

        Assert.Contains(promos!, p => p.Code == "SUMMER20" && !p.Active);
        Assert.Equal(HttpStatusCode.BadRequest, quote.StatusCode);
        var error = await quote.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Contains("Promo code SUMMER20 has expired.", error!.Errors);
    }

    [Fact]
    public async Task Disabling_an_unknown_code_returns_not_found_with_a_message()
    {
        await using var factory = WizPizzaApiFactory.WithSeed(RepositoryPaths.MenuSeed);
        var client = factory.CreateClient();

        var response = await client.PutAsJsonAsync("/promos/NOPE", new SetPromoRequest(false));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Contains("Promo code NOPE was not found.", error!.Errors);
    }
}
