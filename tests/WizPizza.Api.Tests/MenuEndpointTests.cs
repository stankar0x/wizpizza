using System.Net.Http.Json;
using WizPizza.Contracts;

namespace WizPizza.Api.Tests;

// Slice 1: GET /menu returns the menu from the seed, and a seed change shows up without code changes.
public class MenuEndpointTests : IClassFixture<WizPizzaApiFactory>
{
    private readonly WizPizzaApiFactory _factory;

    public MenuEndpointTests(WizPizzaApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Get_menu_returns_sizes_with_dollar_prices()
    {
        var client = _factory.CreateClient();

        var menu = await client.GetFromJsonAsync<MenuResponse>("/menu");

        Assert.NotNull(menu);
        Assert.Contains(menu.Sizes, s => s.Code == "small" && s.Name == "Small" && s.Price == 5.00m);
        Assert.Contains(menu.Sizes, s => s.Code == "large" && s.Price == 12.00m);
    }

    [Fact]
    public async Task Get_menu_returns_toppings_with_category_and_double_flag()
    {
        var client = _factory.CreateClient();

        var menu = await client.GetFromJsonAsync<MenuResponse>("/menu");

        Assert.NotNull(menu);
        Assert.Contains(menu.ToppingCategories, c => c.Code == "premium" && c.PercentOfBasePrice == 11m);
        Assert.Contains(menu.Toppings, t => t.Code == "pepperoni" && t.Category == "basic" && t.AllowsDouble);
        Assert.Contains(menu.Toppings, t => t.Code == "bacon" && t.Category == "premium" && t.AllowsDouble);
        Assert.Contains(menu.Toppings, t => t.Code == "garlic" && t.Category == "premium" && !t.AllowsDouble);
    }

    [Fact]
    public async Task A_topping_added_to_the_seed_appears_without_any_code_change()
    {
        var seedPath = Path.Combine(Path.GetTempPath(), $"wizpizza-seed-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(seedPath, SeedFiles.WithAnchovies);
        try
        {
            await using var factory = WizPizzaApiFactory.WithSeed(seedPath);
            var client = factory.CreateClient();

            var menu = await client.GetFromJsonAsync<MenuResponse>("/menu");

            Assert.NotNull(menu);
            Assert.Contains(menu.Toppings, t => t.Code == "anchovies" && t.Category == "premium");
        }
        finally
        {
            File.Delete(seedPath);
        }
    }
}
