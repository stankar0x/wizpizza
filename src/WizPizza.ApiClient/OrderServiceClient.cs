using System.Net;
using System.Net.Http.Json;
using WizPizza.Contracts;

namespace WizPizza.ApiClient;

// HTTP client for the order service. Every UI talks to the service through this class.
public sealed class OrderServiceClient
{
    private readonly HttpClient _http;

    public OrderServiceClient(HttpClient http) => _http = http;

    public Uri BaseAddress => _http.BaseAddress ?? throw new InvalidOperationException("The order service address is not set.");

    public async Task<MenuResponse> GetMenuAsync(CancellationToken cancellationToken = default) =>
        await _http.GetFromJsonAsync<MenuResponse>("/menu", cancellationToken)
        ?? throw new InvalidOperationException("The order service returned an empty menu.");

    // Places the order. The key identifies this submission: send the same key again to retry (ADR-0008).
    // Throws OrderRejectedException (400), OrderConflictException (409), or HttpRequestException when it cannot be reached.
    public async Task<OrderResponse> SubmitOrderAsync(SubmitOrderRequest request, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/orders") { Content = JsonContent.Create(request) };
        message.Headers.Add("Idempotency-Key", idempotencyKey);
        return await ReadOrderAsync(() => _http.SendAsync(message, cancellationToken), cancellationToken);
    }

    // Slice 6. Each call returns the order as it is now. Refusals throw as they do for submit.
    public Task<OrderResponse> GetOrderAsync(string orderId, CancellationToken cancellationToken = default) =>
        ReadOrderAsync(() => _http.GetAsync($"/orders/{orderId}", cancellationToken), cancellationToken);

    // The version and expected total are what the customer last saw. A changed price comes back as OrderConflictException with the new quote.
    public Task<OrderResponse> UpdateOrderAsync(string orderId, UpdateOrderRequest request, CancellationToken cancellationToken = default) =>
        ReadOrderAsync(() => _http.PutAsJsonAsync($"/orders/{orderId}", request, cancellationToken), cancellationToken);

    public Task<OrderResponse> CancelOrderAsync(string orderId, CancellationToken cancellationToken = default) =>
        ReadOrderAsync(() => _http.PostAsync($"/orders/{orderId}/cancel", null, cancellationToken), cancellationToken);

    public Task<OrderResponse> AdvanceOrderAsync(string orderId, CancellationToken cancellationToken = default) =>
        ReadOrderAsync(() => _http.PostAsync($"/kitchen/orders/{orderId}/advance", null, cancellationToken), cancellationToken);

    private static async Task<OrderResponse> ReadOrderAsync(Func<Task<HttpResponseMessage>> send, CancellationToken cancellationToken)
    {
        using var response = await send();

        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound)
        {
            var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(cancellationToken);
            throw new OrderRejectedException(error?.Errors ?? ["The order was rejected."]);
        }

        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            var conflict = await response.Content.ReadFromJsonAsync<ConflictResponse>(cancellationToken);
            throw new OrderConflictException(conflict?.Errors ?? ["The order conflicts with an earlier one."], conflict?.Quote);
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OrderResponse>(cancellationToken)
            ?? throw new InvalidOperationException("The order service returned an empty order.");
    }

    // ADR-0013. Lists every promo code with its active flag.
    public async Task<IReadOnlyList<PromoStatusDto>> GetPromosAsync(CancellationToken cancellationToken = default) =>
        await _http.GetFromJsonAsync<List<PromoStatusDto>>("/promos", cancellationToken)
        ?? throw new InvalidOperationException("The order service returned no promo codes.");

    // Enables (active: true) or disables (active: false) a promo code. An unknown code throws OrderRejectedException.
    public async Task<PromoStatusDto> SetPromoActiveAsync(string code, bool active, CancellationToken cancellationToken = default)
    {
        using var response = await _http.PutAsJsonAsync($"/promos/{Uri.EscapeDataString(code)}", new SetPromoRequest(active), cancellationToken);

        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound)
        {
            var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(cancellationToken);
            throw new OrderRejectedException(error?.Errors ?? ["The promo code was rejected."]);
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PromoStatusDto>(cancellationToken)
            ?? throw new InvalidOperationException("The order service returned an empty promo status.");
    }

    // Throws OrderRejectedException when the service refuses the order, and HttpRequestException when it cannot be reached.
    public async Task<QuoteResponse> QuoteAsync(QuoteRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await _http.PostAsJsonAsync("/quotes", request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(cancellationToken);
            throw new OrderRejectedException(error?.Errors ?? ["The order was rejected."]);
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<QuoteResponse>(cancellationToken)
            ?? throw new InvalidOperationException("The order service returned an empty quote.");
    }
}
