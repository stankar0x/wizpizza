using System.Net;
using WizPizza.ApiClient;
using WizPizza.Cli;

namespace WizPizza.Cli.Tests;

// Slice 1 CLI action: `menu` prints the menu from the order service. The session is scripted
// over stdin/stdout so the whole command is tested without a terminal.
public class MenuCommandTests
{
    private const string MenuJson = """
    {
      "sizes": [
        { "code": "small", "name": "Small", "price": 5.00 },
        { "code": "large", "name": "Large", "price": 12.00 }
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
    public async Task Menu_command_prints_sizes_with_dollar_prices()
    {
        var output = await RunSession("menu\nquit\n", new CannedHandler(HttpStatusCode.OK, MenuJson));

        Assert.Contains("Small", output);
        Assert.Contains("$5.00", output);
        Assert.Contains("Large", output);
        Assert.Contains("$12.00", output);
    }

    [Fact]
    public async Task Menu_command_lists_toppings_with_their_category_and_whether_double_is_allowed()
    {
        var output = await RunSession("menu\nquit\n", new CannedHandler(HttpStatusCode.OK, MenuJson));

        Assert.Contains("Pepperoni (basic, double allowed)", output);
        Assert.Contains("Bacon (premium, double allowed)", output);
    }

    [Fact]
    public async Task Menu_command_reports_when_the_service_cannot_be_reached_and_the_session_continues()
    {
        var output = await RunSession("menu\nquit\n", new FailingHandler());

        Assert.Contains("Cannot reach the order service", output);
        Assert.Contains("http://localhost:8080", output);
    }

    private static async Task<string> RunSession(string script, HttpMessageHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:8080") };
        var api = new OrderServiceClient(http);
        var output = new StringWriter();
        var app = new CliApp(api, new StringReader(script), output);

        await app.RunAsync();

        return output.ToString();
    }

    private sealed class CannedHandler(HttpStatusCode status, string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
            });
    }

    private sealed class FailingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("connection refused");
    }
}
