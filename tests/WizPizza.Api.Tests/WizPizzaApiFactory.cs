using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WizPizza.Api.Tests;

// Starts the real API with a temporary SQLite database and a seed file (the seed in the repo
// unless the test supplies its own).
public sealed class WizPizzaApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"wizpizza-test-{Guid.NewGuid():N}.db");
    private readonly string _seedPath;
    private readonly string? _autoAdvance;

    // xUnit needs a single public constructor on a class fixture, so the options go through static factories.
    public WizPizzaApiFactory() : this(RepositoryPaths.MenuSeed, null) { }

    private WizPizzaApiFactory(string seedPath, string? autoAdvance)
    {
        _seedPath = seedPath;
        _autoAdvance = autoAdvance;
    }

    public static WizPizzaApiFactory WithSeed(string seedPath) => new(seedPath, null);

    // Starts the service with the --auto-advance flag set to this duration (slice 7).
    public static WizPizzaApiFactory WithAutoAdvance(string interval) => new(RepositoryPaths.MenuSeed, interval);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("WIZPIZZA_DB_PATH", _databasePath);
        builder.UseSetting("WIZPIZZA_SEED_PATH", _seedPath);
        if (_autoAdvance is not null)
        {
            builder.UseSetting("auto-advance", _autoAdvance);
        }
    }

    // The repository closes its database asynchronously, so cleanup must use the async path.
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (File.Exists(_databasePath)) File.Delete(_databasePath);
    }
}

public static class RepositoryPaths
{
    public static string MenuSeed => Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "seed", "menu.json");
}

public static class SeedFiles
{
    // Version 2 of the menu seed: adds one premium topping. Used to prove a seed change needs no code change.
    public const string WithAnchovies = """
    {
      "version": 2,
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
        { "code": "bacon",     "name": "Bacon",     "category": "premium", "allowsDouble": true },
        { "code": "garlic",    "name": "Garlic",    "category": "premium", "allowsDouble": false },
        { "code": "anchovies", "name": "Anchovies", "category": "premium", "allowsDouble": false }
      ]
    }
    """;
}
