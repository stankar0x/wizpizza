using WizPizza.Api;
using WizPizza.Application;
using WizPizza.Contracts;
using WizPizza.Domain;
using WizPizza.Infrastructure;

// Configuration: WIZPIZZA_DB_PATH (SQLite file) and WIZPIZZA_SEED_PATH (menu seed JSON).
var builder = WebApplication.CreateBuilder(args);
var databasePath = builder.Configuration["WIZPIZZA_DB_PATH"] ?? "data/wizpizza.db";
var seedPath = builder.Configuration["WIZPIZZA_SEED_PATH"] ?? "seed/menu.json";

var menuRepository = await SqliteMenuRepository.OpenAsync($"Data Source={databasePath}");
await new MenuSeedImporter(menuRepository).ImportAsync(await File.ReadAllTextAsync(seedPath));

// A factory registration, so the container owns the repository and closes the database when the host is disposed.
builder.Services.AddSingleton<IMenuRepository>(_ => menuRepository);
builder.Services.AddSingleton<QuoteOrder>();

var app = builder.Build();

app.MapGet("/menu", async (IMenuRepository menu) =>
    MenuMapping.ToResponse(await menu.GetMenuAsync()));

app.MapPost("/quotes", async Task<IResult> (QuoteRequest request, QuoteOrder quoteOrder) =>
{
    try
    {
        var quote = await quoteOrder.ExecuteAsync(QuoteMapping.ToLines(request), QuoteMapping.ToTip(request.Tip), request.PromoCode);
        return Results.Ok(QuoteMapping.ToResponse(quote));
    }
    catch (InvalidOrderException ex)
    {
        return Results.BadRequest(new ErrorResponse(ex.Errors));
    }
});

app.Run();

// Lets the integration tests host the API with WebApplicationFactory.
public partial class Program;
