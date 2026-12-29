using WizPizza.Domain;
using WizPizza.Infrastructure;

namespace WizPizza.Infrastructure.Tests;

// ADR-0005 and ADR-0007: promo codes are menu data, validated when the seed is loaded.
public class MenuSeedPromoTests
{
    private const string Seed = """
    {
      "version": 3,
      "taxRatePercent": 6.5,
      "sizes": [ { "code": "small", "name": "Small", "price": 5.00 } ],
      "toppingCategories": [ { "code": "basic", "name": "Basic", "percentOfBasePrice": 8 } ],
      "toppings": [ { "code": "pepperoni", "name": "Pepperoni", "category": "basic", "allowsDouble": true } ],
      "promoCodes": [
        { "code": "ILOVEPIZZA", "kind": "percentOff", "value": 10 },
        { "code": "SAVE5", "kind": "amountOffOverSubtotal", "value": 5.00, "minimumSubtotal": 20.00 }
      ]
    }
    """;

    [Fact]
    public async Task Promo_codes_are_stored_and_read_back()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");

        await new MenuSeedImporter(repository).ImportAsync(Seed);

        var menu = await repository.GetMenuAsync();
        Assert.Contains(menu.Promos, p => p.Code == "ILOVEPIZZA" && p.Kind == PromoKind.PercentOff && p.Value == 10m && p.MinimumSubtotal is null);
        Assert.Contains(menu.Promos, p => p.Code == "SAVE5" && p.Kind == PromoKind.AmountOffOverSubtotal && p.Value == 5m && p.MinimumSubtotal == 20m);
    }

    [Fact]
    public async Task A_promo_with_an_unknown_kind_is_rejected()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var broken = Seed.Replace("\"kind\": \"percentOff\"", "\"kind\": \"bogus\"");

        var error = await Assert.ThrowsAsync<MenuSeedException>(() => new MenuSeedImporter(repository).ImportAsync(broken));

        Assert.Contains("unknown promo kind 'bogus'", error.Message);
    }

    [Fact]
    public async Task A_percentage_promo_above_one_hundred_is_rejected()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var broken = Seed.Replace("\"value\": 10 }", "\"value\": 150 }");

        var error = await Assert.ThrowsAsync<MenuSeedException>(() => new MenuSeedImporter(repository).ImportAsync(broken));

        Assert.Contains("ILOVEPIZZA", error.Message);
        Assert.Contains("percentage", error.Message);
    }

    [Fact]
    public async Task An_amount_promo_without_a_minimum_subtotal_is_rejected()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var broken = Seed.Replace(", \"minimumSubtotal\": 20.00", string.Empty);

        var error = await Assert.ThrowsAsync<MenuSeedException>(() => new MenuSeedImporter(repository).ImportAsync(broken));

        Assert.Contains("SAVE5", error.Message);
        Assert.Contains("minimumSubtotal", error.Message);
    }

    [Fact]
    public async Task A_duplicate_promo_code_is_rejected_ignoring_case()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var broken = Seed.Replace("\"code\": \"SAVE5\"", "\"code\": \"save5\"");
        broken = broken.Replace("\"code\": \"ILOVEPIZZA\"", "\"code\": \"SAVE5\"");

        var error = await Assert.ThrowsAsync<MenuSeedException>(() => new MenuSeedImporter(repository).ImportAsync(broken));

        Assert.Contains("Duplicate promo code 'SAVE5'", error.Message);
    }
}
