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

// Orders live in the same database file, on their own connection (ADR-0008).
var orderRepository = await SqliteOrderRepository.OpenAsync($"Data Source={databasePath}");

builder.Services.AddSingleton<IMenuRepository>(_ => menuRepository);
builder.Services.AddSingleton<IOrderRepository>(_ => orderRepository);
builder.Services.AddSingleton<QuoteOrder>();
builder.Services.AddSingleton<SubmitOrder>();
builder.Services.AddSingleton<ManageOrder>();

// Optional timer (slice 7, ADR-0009): off unless --auto-advance <duration> is given.
var autoAdvance = builder.Configuration["auto-advance"];
if (autoAdvance is not null)
{
    builder.Services.AddSingleton(new AutoAdvanceOptions(AutoAdvanceInterval.Parse(autoAdvance)));
    builder.Services.AddHostedService<AutoAdvanceService>();
}

var app = builder.Build();

// The container does not reliably dispose instances it was handed by a factory, so the repositories are
// closed explicitly when the host stops. Otherwise the database file stays locked (and tests cannot delete it).
app.Lifetime.ApplicationStopped.Register(() =>
{
    orderRepository.Dispose();
    menuRepository.Dispose();
});

app.MapGet("/menu", async (IMenuRepository menu) =>
    MenuMapping.ToResponse(await menu.GetMenuAsync()));

// ADR-0013: list promo codes with their active flag, and enable or disable (expire) one.
app.MapGet("/promos", async (IMenuRepository menu) =>
    (await menu.GetMenuAsync()).Promos.Select(p => new PromoStatusDto(p.Code, p.Active)).ToList());

app.MapPut("/promos/{code}", async Task<IResult> (string code, SetPromoRequest request, IMenuRepository menu) =>
{
    var normalized = code.Trim().ToUpperInvariant();
    if (!await menu.SetPromoActiveAsync(normalized, request.Active))
    {
        return Results.NotFound(new ErrorResponse([$"Promo code {normalized} was not found."]));
    }

    return Results.Ok(new PromoStatusDto(normalized, request.Active));
});

app.MapPost("/quotes", async Task<IResult> (QuoteRequest request, QuoteOrder quoteOrder) =>
{
    try
    {
        var quote = await quoteOrder.ExecuteAsync(QuoteMapping.ToLines(request.Lines), QuoteMapping.ToTip(request.Tip), request.PromoCode);
        return Results.Ok(QuoteMapping.ToResponse(quote));
    }
    catch (InvalidOrderException ex)
    {
        return Results.BadRequest(new ErrorResponse(ex.Errors));
    }
});

// The client sends a key it generated for this submission, and repeats the same key on a retry (ADR-0008).
app.MapPost("/orders", async Task<IResult> (HttpRequest http, SubmitOrderRequest request, SubmitOrder submitOrder) =>
{
    var key = http.Headers["Idempotency-Key"].ToString().Trim();
    if (key.Length == 0)
    {
        return Results.BadRequest(new ErrorResponse(["Idempotency-Key header is required."]));
    }

    try
    {
        var result = await submitOrder.ExecuteAsync(
            key,
            QuoteMapping.ToLines(request.Lines),
            QuoteMapping.ToTip(request.Tip),
            request.PromoCode,
            request.ExpectedTotal);

        var body = OrderMapping.ToResponse(result.Order);
        return result.IsReplay
            ? Results.Ok(body)
            : Results.Created($"/orders/{result.Order.Id}", body);
    }
    catch (InvalidOrderException ex)
    {
        return Results.BadRequest(new ErrorResponse(ex.Errors));
    }
    catch (IdempotencyKeyConflictException ex)
    {
        return Results.Conflict(new ConflictResponse([ex.Message], null));
    }
    catch (PriceChangedException ex)
    {
        return Results.Conflict(new ConflictResponse(
            ["The price changed. Review the new total and send again."],
            QuoteMapping.ToResponse(ex.Quote)));
    }
});

// Slice 6: read, change and cancel a placed order, and move it on in the kitchen (ADR-0008, ADR-0009).
app.MapGet("/orders/{id}", (string id, ManageOrder manage) =>
    OrderResults.ForOrderAsync(() => manage.GetAsync(id)));

app.MapPut("/orders/{id}", (string id, UpdateOrderRequest request, ManageOrder manage) =>
    OrderResults.ForOrderAsync(() => manage.UpdateAsync(
        id,
        request.Version,
        QuoteMapping.ToLines(request.Lines),
        QuoteMapping.ToTip(request.Tip),
        request.PromoCode,
        request.ExpectedTotal)));

app.MapPost("/orders/{id}/cancel", (string id, ManageOrder manage) =>
    OrderResults.ForOrderAsync(() => manage.CancelAsync(id)));

app.MapPost("/kitchen/orders/{id}/advance", (string id, ManageOrder manage) =>
    OrderResults.ForOrderAsync(() => manage.AdvanceAsync(id)));

app.Run();

// Lets the integration tests host the API with WebApplicationFactory.
public partial class Program;
