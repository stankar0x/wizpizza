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
}
