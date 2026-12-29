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
    public async Task<SubmitOrderResponse> SubmitOrderAsync(SubmitOrderRequest request, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "/orders") { Content = JsonContent.Create(request) };
        message.Headers.Add("Idempotency-Key", idempotencyKey);
        using var response = await _http.SendAsync(message, cancellationToken);

        if (response.StatusCode == HttpStatusCode.BadRequest)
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
        return await response.Content.ReadFromJsonAsync<SubmitOrderResponse>(cancellationToken)
            ?? throw new InvalidOperationException("The order service returned an empty order.");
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
