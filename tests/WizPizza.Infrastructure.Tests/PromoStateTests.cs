using WizPizza.Infrastructure;

namespace WizPizza.Infrastructure.Tests;

// ADR-0013: a promo's active flag is stored apart from the seed, so a seed upgrade never re-enables a disabled code.
public class PromoStateTests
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
    public async Task A_promo_is_active_when_it_has_never_been_changed()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        await new MenuSeedImporter(repository).ImportAsync(Seed);

        var menu = await repository.GetMenuAsync();

        Assert.All(menu.Promos, promo => Assert.True(promo.Active));
    }

    [Fact]
    public async Task Disabling_a_promo_is_read_back_as_inactive_and_the_others_stay_active()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        await new MenuSeedImporter(repository).ImportAsync(Seed);

        var found = await repository.SetPromoActiveAsync("SAVE5", active: false);

        var menu = await repository.GetMenuAsync();
        Assert.True(found);
        Assert.Contains(menu.Promos, p => p.Code == "SAVE5" && !p.Active);
        Assert.Contains(menu.Promos, p => p.Code == "ILOVEPIZZA" && p.Active);
    }

    [Fact]
    public async Task Enabling_a_disabled_promo_makes_it_active_again()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        await new MenuSeedImporter(repository).ImportAsync(Seed);
        await repository.SetPromoActiveAsync("SAVE5", active: false);

        await repository.SetPromoActiveAsync("SAVE5", active: true);

        var menu = await repository.GetMenuAsync();
        Assert.Contains(menu.Promos, p => p.Code == "SAVE5" && p.Active);
    }

    [Fact]
    public async Task Setting_the_flag_for_an_unknown_code_reports_not_found_and_changes_nothing()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        await new MenuSeedImporter(repository).ImportAsync(Seed);

        var found = await repository.SetPromoActiveAsync("NOPE", active: false);

        Assert.False(found);
        var menu = await repository.GetMenuAsync();
        Assert.Equal(2, menu.Promos.Count);
        Assert.All(menu.Promos, promo => Assert.True(promo.Active));
    }

    [Fact]
    public async Task A_seed_entry_with_enabled_false_starts_the_code_expired()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var withDisabled = Seed.Replace("\"value\": 5.00, \"minimumSubtotal\": 20.00 }", "\"value\": 5.00, \"minimumSubtotal\": 20.00, \"enabled\": false }");

        await new MenuSeedImporter(repository).ImportAsync(withDisabled);

        var menu = await repository.GetMenuAsync();
        Assert.Contains(menu.Promos, p => p.Code == "SAVE5" && !p.Active);
        Assert.Contains(menu.Promos, p => p.Code == "ILOVEPIZZA" && p.Active);
    }

    [Fact]
    public async Task A_seed_upgrade_sets_the_enabled_flag_it_carries_over_an_earlier_api_change()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        await new MenuSeedImporter(repository).ImportAsync(Seed);
        await repository.SetPromoActiveAsync("SAVE5", active: true);
        var upgraded = Seed.Replace("\"version\": 3", "\"version\": 4")
            .Replace("\"value\": 5.00, \"minimumSubtotal\": 20.00 }", "\"value\": 5.00, \"minimumSubtotal\": 20.00, \"enabled\": false }");

        await new MenuSeedImporter(repository).ImportAsync(upgraded);

        var menu = await repository.GetMenuAsync();
        Assert.Equal(4, await repository.GetSeedVersionAsync());
        Assert.Contains(menu.Promos, p => p.Code == "SAVE5" && !p.Active);
    }

    [Fact]
    public async Task Editing_enabled_without_raising_the_version_changes_nothing()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        await new MenuSeedImporter(repository).ImportAsync(Seed);
        var edited = Seed.Replace("\"value\": 5.00, \"minimumSubtotal\": 20.00 }", "\"value\": 5.00, \"minimumSubtotal\": 20.00, \"enabled\": false }");

        await new MenuSeedImporter(repository).ImportAsync(edited);

        var menu = await repository.GetMenuAsync();
        Assert.Contains(menu.Promos, p => p.Code == "SAVE5" && p.Active);
    }
}
