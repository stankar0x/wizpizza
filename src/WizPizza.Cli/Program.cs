using WizPizza.ApiClient;
using WizPizza.Cli;

// The order service address defaults to the one published by docker compose.
var baseUrl = Environment.GetEnvironmentVariable("WIZPIZZA_API_URL") ?? "http://localhost:8080";
var http = new HttpClient { BaseAddress = new Uri(baseUrl) };

// The builder's order is kept in a file so a restart can pick it up (slice 8). WIZPIZZA_STATE_PATH moves the file.
var statePath = Environment.GetEnvironmentVariable("WIZPIZZA_STATE_PATH")
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".wizpizza", "order-state.json");

await new CliApp(new OrderServiceClient(http), Console.In, Console.Out, new FileOrderStateStore(statePath)).RunAsync();
