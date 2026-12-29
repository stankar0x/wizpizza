using WizPizza.Infrastructure;

namespace WizPizza.Infrastructure.Tests;

// ADR-0007: the menu is loaded from a versioned seed file. A higher version applies its
// changes once; an equal or lower version leaves the database alone.
public class MenuSeedImporterTests
{
    private const string SeedV1 = """
    {
      "version": 1,
      "taxRatePercent": 6.5,
      "sizes": [
        { "code": "small",  "name": "Small",  "price": 5.00 },
        { "code": "medium", "name": "Medium", "price": 7.00 },
        { "code": "large",  "name": "Large",  "price": 12.00 }
      ],
      "toppingCategories": [
        { "code": "basic",   "name": "Basic",   "percentOfBasePrice": 8 },
        { "code": "premium", "name": "Premium", "percentOfBasePrice": 11 }
      ],
      "toppings": [
        { "code": "pepperoni", "name": "Pepperoni", "category": "basic",   "allowsDouble": true },
        { "code": "bacon",     "name": "Bacon",     "category": "premium", "allowsDouble": true }
      ]
    }
    """;

    [Fact]
    public async Task Importing_into_an_empty_database_stores_sizes_categories_and_toppings()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var importer = new MenuSeedImporter(repository);

        await importer.ImportAsync(SeedV1);

        var menu = await repository.GetMenuAsync();
        Assert.Contains(menu.Sizes, s => s.Code == "small" && s.Price == 5.00m);
        Assert.Contains(menu.ToppingCategories, c => c.Code == "premium" && c.PercentOfBasePrice == 11m);
        Assert.Contains(menu.Toppings, t => t.Code == "pepperoni" && t.CategoryCode == "basic" && t.AllowsDouble);
        Assert.Equal(1, await repository.GetSeedVersionAsync());
    }

    [Fact]
    public async Task Importing_the_same_version_again_leaves_the_database_alone()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var importer = new MenuSeedImporter(repository);
        await importer.ImportAsync(SeedV1);

        var changedPrice = SeedV1.Replace("\"price\": 5.00", "\"price\": 9.00");
        await importer.ImportAsync(changedPrice);

        var menu = await repository.GetMenuAsync();
        Assert.Contains(menu.Sizes, s => s.Code == "small" && s.Price == 5.00m);
    }

    [Fact]
    public async Task A_higher_version_applies_changed_and_new_entries()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var importer = new MenuSeedImporter(repository);
        await importer.ImportAsync(SeedV1);

        var v2 = SeedV1
            .Replace("\"version\": 1", "\"version\": 2")
            .Replace("\"allowsDouble\": true }\n      ],", "\"allowsDouble\": false }\n      ],")
            .Replace("\"name\": \"Bacon\",     \"category\": \"premium\", \"allowsDouble\": true }",
                     "\"name\": \"Bacon\",     \"category\": \"premium\", \"allowsDouble\": true },\n        { \"code\": \"anchovies\", \"name\": \"Anchovies\", \"category\": \"premium\", \"allowsDouble\": false }");
        await importer.ImportAsync(v2);

        var menu = await repository.GetMenuAsync();
        Assert.Contains(menu.Toppings, t => t.Code == "anchovies" && t.CategoryCode == "premium");
        Assert.Equal(2, await repository.GetSeedVersionAsync());
    }

    [Fact]
    public async Task A_lower_version_is_ignored()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var importer = new MenuSeedImporter(repository);
        await importer.ImportAsync(SeedV1.Replace("\"version\": 1", "\"version\": 3"));

        await importer.ImportAsync(SeedV1.Replace("\"price\": 5.00", "\"price\": 1.00"));

        var menu = await repository.GetMenuAsync();
        Assert.Contains(menu.Sizes, s => s.Code == "small" && s.Price == 5.00m);
        Assert.Equal(3, await repository.GetSeedVersionAsync());
    }

    [Fact]
    public async Task A_topping_with_an_unknown_category_is_rejected_and_nothing_is_written()
    {
        await using var repository = await SqliteMenuRepository.OpenAsync("Data Source=:memory:");
        var importer = new MenuSeedImporter(repository);
        var broken = SeedV1.Replace("\"category\": \"premium\"", "\"category\": \"premum\"");

        var error = await Assert.ThrowsAsync<MenuSeedException>(() => importer.ImportAsync(broken));

        Assert.Contains("premum", error.Message);
        var menu = await repository.GetMenuAsync();
        Assert.Empty(menu.Sizes);
        Assert.Null(await repository.GetSeedVersionAsync());
    }
}
