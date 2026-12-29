using System.Net;
using System.Text.Json;
using WizPizza.ApiClient;
using WizPizza.Cli;
using WizPizza.Contracts;

namespace WizPizza.Cli.Tests;

// Slice 2 CLI actions: add, remove and show. The service is faked so the CLI's behaviour is tested on its own.
public class OrderBuilderTests
{
    [Fact]
    public async Task Add_sends_the_line_as_typed_and_prints_the_order_and_total()
    {
        var service = new FakeOrderService();

        var output = await RunAsync(service, "add 1 large double:pepperoni onions\nquit\n");

        var request = Assert.Single(service.QuoteBodies);
        Assert.Contains("\"size\":\"large\"", request);
        Assert.Contains("\"quantity\":1", request);
        Assert.Contains("\"topping\":\"pepperoni\",\"double\":true", request);
        Assert.Contains("\"topping\":\"onions\",\"double\":false", request);
        Assert.Contains("1 x Large pizza", output);
        Assert.Contains("Total: $1.00", output);
    }

    [Fact]
    public async Task Add_with_a_quantity_that_is_not_a_number_is_reported_and_nothing_is_sent()
    {
        var service = new FakeOrderService();

        var output = await RunAsync(service, "add two large\nquit\n");

        Assert.Empty(service.QuoteBodies);
        Assert.Contains("Quantity must be a whole number", output);
    }

    [Fact]
    public async Task Add_without_a_size_shows_usage_and_sends_nothing()
    {
        var service = new FakeOrderService();

        var output = await RunAsync(service, "add 1\nquit\n");

        Assert.Empty(service.QuoteBodies);
        Assert.Contains("Usage: add <quantity> <size> [toppings]", output);
    }

    [Fact]
    public async Task A_rejected_line_is_not_added_and_the_error_is_shown()
    {
        var service = new FakeOrderService();

        var output = await RunAsync(service, "add 1 small pepperoni\nadd 1 large double:onions\nshow\nquit\n");

        Assert.Contains("Onions cannot be doubled.", output);
        var lastRequest = service.QuoteBodies.Last();
        Assert.Single(JsonDocument.Parse(lastRequest).RootElement.GetProperty("lines").EnumerateArray());
    }

    [Fact]
    public async Task Remove_takes_out_the_numbered_line_and_reprices()
    {
        var service = new FakeOrderService();

        var output = await RunAsync(service, "add 1 small pepperoni\nadd 1 large\nremove 1\nquit\n");

        var lastRequest = service.QuoteBodies.Last();
        var lines = JsonDocument.Parse(lastRequest).RootElement.GetProperty("lines").EnumerateArray().ToList();
        Assert.Single(lines);
        Assert.Equal("large", lines[0].GetProperty("size").GetString());
        Assert.Contains("1 x Large pizza", output);
    }

    [Fact]
    public async Task Remove_of_a_line_that_does_not_exist_says_so()
    {
        var service = new FakeOrderService();

        var output = await RunAsync(service, "add 1 small\nremove 5\nquit\n");

        Assert.Contains("No line 5.", output);
    }

    [Fact]
    public async Task Show_on_an_empty_order_says_it_is_empty_and_sends_nothing()
    {
        var service = new FakeOrderService();

        var output = await RunAsync(service, "show\nquit\n");

        Assert.Empty(service.QuoteBodies);
        Assert.Contains("Your order is empty.", output);
    }

    [Fact]
    public async Task When_the_service_is_unreachable_the_last_total_is_shown_as_out_of_date()
    {
        var service = new FakeOrderService { FailAfterQuotes = 1 };

        var output = await RunAsync(service, "add 1 small pepperoni\nshow\nquit\n");

        Assert.Contains("Total: $1.00", output);
        Assert.Contains("Cannot reach the order service", output);
        Assert.Contains("out of date", output);
    }

    [Fact]
    public async Task Tip_percent_is_sent_with_the_order()
    {
        var service = new FakeOrderService();

        await RunAsync(service, "add 1 small\ntip 15%\nquit\n");

        var tip = JsonDocument.Parse(service.QuoteBodies.Last()).RootElement.GetProperty("tip");
        Assert.Equal("percent", tip.GetProperty("type").GetString());
        Assert.Equal(15m, tip.GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Tip_dollars_is_sent_with_the_order()
    {
        var service = new FakeOrderService();

        await RunAsync(service, "add 1 small\ntip $2.50\nquit\n");

        var tip = JsonDocument.Parse(service.QuoteBodies.Last()).RootElement.GetProperty("tip");
        Assert.Equal("dollars", tip.GetProperty("type").GetString());
        Assert.Equal(2.50m, tip.GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Tip_none_removes_the_tip()
    {
        var service = new FakeOrderService();

        await RunAsync(service, "add 1 small\ntip $2.50\ntip none\nquit\n");

        var tip = JsonDocument.Parse(service.QuoteBodies.Last()).RootElement.GetProperty("tip");
        Assert.Equal("none", tip.GetProperty("type").GetString());
    }

    [Fact]
    public async Task A_tip_that_is_not_dollars_percent_or_none_is_reported_and_nothing_is_sent()
    {
        var service = new FakeOrderService();

        var output = await RunAsync(service, "add 1 small\ntip lots\nquit\n");

        Assert.Single(service.QuoteBodies);
        Assert.Contains("Tip must be like $2.50, 15%, or none.", output);
    }

    [Fact]
    public async Task A_tip_set_on_an_empty_order_waits_for_pizzas()
    {
        var service = new FakeOrderService();

        var output = await RunAsync(service, "tip 15%\nquit\n");

        Assert.Empty(service.QuoteBodies);
        Assert.Contains("Add pizzas to see the total.", output);
    }

    [Fact]
    public async Task A_service_refused_tip_keeps_the_previous_tip()
    {
        var service = new FakeOrderService();

        var output = await RunAsync(service, "add 1 small\ntip $2.50\ntip 150%\nshow\nquit\n");

        var tip = JsonDocument.Parse(service.QuoteBodies.Last()).RootElement.GetProperty("tip");
        Assert.Equal("dollars", tip.GetProperty("type").GetString());
        Assert.Contains("Tip percentage cannot be more than 100.", output);
    }

    internal static async Task<string> RunAsync(FakeOrderService service, string script)
    {
        var http = new HttpClient(service) { BaseAddress = new Uri("http://localhost:8080") };
        var output = new StringWriter();
        var app = new CliApp(new OrderServiceClient(http), new StringReader(script), output);
        await app.RunAsync();
        return output.ToString();
    }

    // Stands in for the order service: records each quote request, prices every line at $1.00 for the
    // test's purposes, and refuses doubled onions the way the real service does.
    internal sealed class FakeOrderService : HttpMessageHandler
    {
        public List<string> QuoteBodies { get; } = [];

        // Once this many quotes have been sent, every further request fails as if the service were down.
        public int? FailAfterQuotes { get; init; }

        public List<(string Key, string Body)> OrderPosts { get; } = [];

        // When set, the next order post is dropped as if the connection timed out.
        public bool FailNextOrderPost { get; set; }

        // When set, the next order post is refused because the price has changed to this total.
        public decimal? ChangedTotalOnce { get; set; }

        // When set, the next order change (PUT) is refused because the price has changed to this total.
        public decimal? ChangedUpdateTotalOnce { get; set; }

        public List<(string Id, string Body)> OrderUpdates { get; } = [];

        public List<string> Cancels { get; } = [];

        private readonly Dictionary<string, string> _orderIdsByKey = [];
        private readonly Dictionary<string, StoredOrder> _orders = [];

        private sealed record StoredOrder(string Id, string Status, int Version, IReadOnlyList<LineItemDto> Lines, TipDto Tip, string? PromoCode, decimal Total);

        private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/orders")
            {
                return await HandleOrderAsync(request, cancellationToken);
            }

            if (request.RequestUri.AbsolutePath.StartsWith("/orders/") || request.RequestUri.AbsolutePath.StartsWith("/kitchen/"))
            {
                return await HandleOrderItemAsync(request, cancellationToken);
            }

            if (FailAfterQuotes is { } limit && QuoteBodies.Count >= limit)
            {
                throw new HttpRequestException("connection refused");
            }

            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            QuoteBodies.Add(body);

            if (body.Contains("\"topping\":\"onions\",\"double\":true"))
            {
                return Json(HttpStatusCode.BadRequest, new ErrorResponse(["Onions cannot be doubled."]));
            }

            var root = JsonDocument.Parse(body).RootElement;
            var promo = root.TryGetProperty("promoCode", out var promoElement) && promoElement.ValueKind == JsonValueKind.String
                ? promoElement.GetString()
                : null;
            if (promo == "FREEPIZZA")
            {
                return Json(HttpStatusCode.BadRequest, new ErrorResponse(["Unknown promo code 'FREEPIZZA'."]));
            }

            var tipRequest = JsonDocument.Parse(body).RootElement.GetProperty("tip");
            if (tipRequest.GetProperty("type").GetString() == "percent" && tipRequest.GetProperty("amount").GetDecimal() > 100m)
            {
                return Json(HttpStatusCode.BadRequest, new ErrorResponse(["Tip percentage cannot be more than 100."]));
            }

            var lines = JsonDocument.Parse(body).RootElement.GetProperty("lines").EnumerateArray()
                .Select(l => new QuotedLineDto(Describe(l), 1.00m)).ToList();
            var subtotal = lines.Sum(l => l.LineTotal);
            var discount = promo == "SAVE5" ? 5.00m : 0m;
            var quote = new QuoteResponse(subtotal, 0m, 0m, subtotal - discount, lines, discount, discount > 0 ? promo : null, null);
            return Json(HttpStatusCode.OK, quote);
        }

        private async Task<HttpResponseMessage> HandleOrderAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            var key = request.Headers.GetValues("Idempotency-Key").Single();

            // The order reaches the service even when the reply is lost; that is the timeout the retry must survive.
            OrderPosts.Add((key, body));
            if (FailNextOrderPost)
            {
                FailNextOrderPost = false;
                throw new HttpRequestException("connection refused");
            }

            var total = JsonDocument.Parse(body).RootElement.GetProperty("expectedTotal").GetDecimal();
            if (ChangedTotalOnce is { } changed)
            {
                ChangedTotalOnce = null;
                var current = new QuoteResponse(changed, 0m, 0m, changed, []);
                return Json(HttpStatusCode.Conflict, new ConflictResponse(["The price changed. Review the new total and send again."], current));
            }

            var isReplay = _orderIdsByKey.ContainsKey(key);
            if (!isReplay)
            {
                var submitted = JsonSerializer.Deserialize<SubmitOrderRequest>(body, Web)!;
                var id = $"ORD-{_orderIdsByKey.Count + 1}";
                _orderIdsByKey[key] = id;
                _orders[id] = new StoredOrder(id, "Not Started", 1, submitted.Lines ?? [], submitted.Tip ?? new TipDto("none", 0m), submitted.PromoCode, total);
            }

            return Json(isReplay ? HttpStatusCode.OK : HttpStatusCode.Created, Render(_orders[_orderIdsByKey[key]]));
        }

        // GET, PUT and cancel on /orders/{id}, and the kitchen's advance on /kitchen/orders/{id}/advance.
        private async Task<HttpResponseMessage> HandleOrderItemAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath.Trim('/').Split('/');
            var isKitchen = path[0] == "kitchen";
            var id = isKitchen ? path[2] : path[1];
            if (!_orders.TryGetValue(id, out var order))
            {
                return Json(HttpStatusCode.NotFound, new ErrorResponse([$"Order {id} was not found."]));
            }

            if (isKitchen)
            {
                var next = order.Status switch
                {
                    "Not Started" => "Started",
                    "Started" => "Ready for Pickup",
                    "Ready for Pickup" => "Delivered",
                    _ => null,
                };
                if (next is null)
                {
                    return Json(HttpStatusCode.Conflict, new ConflictResponse([$"This order is {order.Status} and cannot be advanced."], null));
                }

                order = order with { Status = next, Version = order.Version + 1 };
                _orders[id] = order;
                return Json(HttpStatusCode.OK, Render(order));
            }

            if (request.Method == HttpMethod.Get)
            {
                return Json(HttpStatusCode.OK, Render(order));
            }

            if (path.Length == 3 && path[2] == "cancel")
            {
                Cancels.Add(id);
                if (order.Status == "Cancelled") return Json(HttpStatusCode.OK, Render(order));
                if (order.Status != "Not Started")
                {
                    return Json(HttpStatusCode.Conflict, new ConflictResponse(["Only orders that have not started can be cancelled."], null));
                }

                order = order with { Status = "Cancelled", Version = order.Version + 1 };
                _orders[id] = order;
                return Json(HttpStatusCode.OK, Render(order));
            }

            // PUT /orders/{id}
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            OrderUpdates.Add((id, body));
            var update = JsonSerializer.Deserialize<UpdateOrderRequest>(body, Web)!;
            if (order.Status != "Not Started")
            {
                return Json(HttpStatusCode.Conflict, new ConflictResponse(["Only orders that have not started can be changed."], null));
            }

            if (update.Version != order.Version)
            {
                return Json(HttpStatusCode.Conflict, new ConflictResponse(["The order changed since you loaded it. Reload it and try again."], null));
            }

            if (ChangedUpdateTotalOnce is { } changed)
            {
                ChangedUpdateTotalOnce = null;
                var current = new QuoteResponse(changed, 0m, 0m, changed, []);
                return Json(HttpStatusCode.Conflict, new ConflictResponse(["The price changed. Review the new total and send again."], current));
            }

            order = order with
            {
                Lines = update.Lines ?? [],
                Tip = update.Tip ?? new TipDto("none", 0m),
                PromoCode = update.PromoCode,
                Total = update.ExpectedTotal,
                Version = order.Version + 1,
            };
            _orders[id] = order;
            return Json(HttpStatusCode.OK, Render(order));
        }

        private static OrderResponse Render(StoredOrder order) => new(
            order.Id,
            order.Status,
            order.Version,
            new QuoteResponse(order.Total, 0m, 0m, order.Total, []),
            order.Lines,
            order.Tip,
            order.PromoCode);

        private static string Describe(JsonElement line)
        {
            var size = line.GetProperty("size").GetString() ?? string.Empty;
            var name = char.ToUpperInvariant(size[0]) + size[1..];
            return $"{line.GetProperty("quantity").GetInt32()} x {name} pizza";
        }

        private static HttpResponseMessage Json<T>(HttpStatusCode status, T value) => new(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(value), System.Text.Encoding.UTF8, "application/json")
        };
    }
}
