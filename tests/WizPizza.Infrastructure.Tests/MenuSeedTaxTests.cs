using WizPizza.Infrastructure;

namespace WizPizza.Infrastructure.Tests;

// ADR-0007 and ADR-0004: the tax rate is menu data, versioned with the seed like everything else.
public class MenuSeedTaxTests
{
    private const string Seed = """
    {
      "version": 1,
      "taxRatePercent": 6.5,
      "sizes": [ { "code": "small", "name": "Small", "price": 5.00 } ],
      "toppingCategories": [ { "code": "basic", "name": "Basic", "percentOfBasePrice": 8 } ],
      "toppings": [ { "code": "pepperoni", "name": "Pepperoni", "category": "basic", "allowsDouble": true } ]
    }
    """;

    [Fact]
    public async Task The_tax_rate_is_stored_and_read_back()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");

        await new MenuSeedImporter(repository).ImportAsync(Seed);

        var menu = await repository.GetMenuAsync();
        Assert.Equal(6.5m, menu.TaxRatePercent);
    }

    [Fact]
    public async Task A_higher_seed_version_changes_the_tax_rate()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var importer = new MenuSeedImporter(repository);
        await importer.ImportAsync(Seed);

        await importer.ImportAsync(Seed.Replace("\"version\": 1", "\"version\": 2").Replace("6.5", "10"));

        var menu = await repository.GetMenuAsync();
        Assert.Equal(10m, menu.TaxRatePercent);
    }

    [Fact]
    public async Task A_seed_without_a_tax_rate_is_rejected()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var withoutTax = Seed.Replace("\"taxRatePercent\": 6.5,", string.Empty);

        var error = await Assert.ThrowsAsync<MenuSeedException>(() => new MenuSeedImporter(repository).ImportAsync(withoutTax));

        Assert.Contains("taxRatePercent", error.Message);
    }
}
