using WizPizza.ApiClient;
using WizPizza.Cli;

// The order service address defaults to the one published by docker compose.
var baseUrl = Environment.GetEnvironmentVariable("WIZPIZZA_API_URL") ?? "http://localhost:8080";
var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

await new CliApp(new OrderServiceClient(http), Console.In, Console.Out).RunAsync();
