using WizPizza.Api;
using WizPizza.Application;
using WizPizza.Infrastructure;

// Configuration: WIZPIZZA_DB_PATH (SQLite file) and WIZPIZZA_SEED_PATH (menu seed JSON).
var builder = WebApplication.CreateBuilder(args);
var databasePath = builder.Configuration["WIZPIZZA_DB_PATH"] ?? "data/wizpizza.db";
var seedPath = builder.Configuration["WIZPIZZA_SEED_PATH"] ?? "seed/menu.json";

var menuRepository = await SqliteMenuRepository.OpenAsync($"Data Source={databasePath}");
await new MenuSeedImporter(menuRepository).ImportAsync(await File.ReadAllTextAsync(seedPath));

// A factory registration, so the container owns the repository and closes the database when the host is disposed.
builder.Services.AddSingleton<IMenuRepository>(_ => menuRepository);

var app = builder.Build();

app.MapGet("/menu", async (IMenuRepository menu) =>
    MenuMapping.ToResponse(await menu.GetMenuAsync()));

app.Run();

// Lets the integration tests host the API with WebApplicationFactory.
public partial class Program;
