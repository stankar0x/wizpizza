using System.Net;
using WizPizza.ApiClient;
using WizPizza.Cli;

namespace WizPizza.Cli.Tests;

// ADR-0013 CLI actions: `promos` lists codes; `promos enable CODE` and `promos disable CODE` set the flag.
// Separate from `promo CODE`, which puts a code on the order being built.
public class PromoAdminCommandTests
{
    private const string PromoListJson = """
    [
      { "code": "ILOVEPIZZA", "active": true },
      { "code": "SAVE5", "active": false }
    ]
    """;

    [Fact]
    public async Task Promos_lists_each_code_as_active_or_expired()
    {
        var handler = new RecordingHandler((_, _) => (HttpStatusCode.OK, PromoListJson));

        var output = await RunSession("promos\nquit\n", handler);

        Assert.Contains("ILOVEPIZZA  active", output);
        Assert.Contains("SAVE5  expired", output);
        Assert.Equal(HttpMethod.Get, handler.Requests[0].Method);
        Assert.Equal("/promos", handler.Requests[0].Path);
    }

    [Fact]
    public async Task Promos_disable_sends_the_flag_and_says_the_code_is_expired()
    {
        var handler = new RecordingHandler((_, _) => (HttpStatusCode.OK, """{ "code": "SAVE5", "active": false }"""));

        var output = await RunSession("promos disable save5\nquit\n", handler);

        Assert.Equal(HttpMethod.Put, handler.Requests[0].Method);
        Assert.Equal("/promos/SAVE5", handler.Requests[0].Path);
        Assert.Contains("\"active\":false", handler.Requests[0].Body);
        Assert.Contains("SAVE5 is now expired.", output);
    }

    [Fact]
    public async Task Promos_enable_sends_the_flag_and_says_the_code_is_active()
    {
        var handler = new RecordingHandler((_, _) => (HttpStatusCode.OK, """{ "code": "SAVE5", "active": true }"""));

        var output = await RunSession("promos enable SAVE5\nquit\n", handler);

        Assert.Contains("\"active\":true", handler.Requests[0].Body);
        Assert.Contains("SAVE5 is now active.", output);
    }

    [Fact]
    public async Task Promos_disable_of_an_unknown_code_shows_the_service_message()
    {
        var handler = new RecordingHandler((_, _) => (HttpStatusCode.NotFound, """{ "errors": ["Promo code NOPE was not found."] }"""));

        var output = await RunSession("promos disable nope\nquit\n", handler);

        Assert.Contains("Promo code NOPE was not found.", output);
    }

    [Fact]
    public async Task Promos_without_a_service_says_it_cannot_be_reached()
    {
        var output = await RunSession("promos\nquit\n", new FailingHandler());

        Assert.Contains("Cannot reach the order service", output);
    }

    [Fact]
    public async Task Promos_enable_without_a_code_prints_usage()
    {
        var handler = new RecordingHandler((_, _) => (HttpStatusCode.OK, PromoListJson));

        var output = await RunSession("promos enable\nquit\n", handler);

        Assert.Empty(handler.Requests);
        Assert.Contains("Usage: promos enable <code> | promos disable <code>", output);
    }

    private static async Task<string> RunSession(string script, HttpMessageHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:8080") };
        var api = new OrderServiceClient(http);
        var output = new StringWriter();
        var app = new CliApp(api, new StringReader(script), output, new NullOrderStateStore());
        await app.RunAsync();
        return output.ToString();
    }

    private sealed record Sent(HttpMethod Method, string Path, string Body);

    private sealed class RecordingHandler(Func<HttpRequestMessage, string, (HttpStatusCode Status, string Json)> respond) : HttpMessageHandler
    {
        public List<Sent> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new Sent(request.Method, request.RequestUri!.AbsolutePath, body));
            var (status, json) = respond(request, body);
            return new HttpResponseMessage(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
        }
    }

    private sealed class FailingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("connection refused");
    }
}
