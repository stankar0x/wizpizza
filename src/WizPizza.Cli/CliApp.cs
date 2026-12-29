using System.Globalization;
using WizPizza.ApiClient;
using WizPizza.Contracts;

namespace WizPizza.Cli;

// The interactive order builder. Reads commands from input and writes to output, so a test can script a session.
public sealed class CliApp(OrderServiceClient api, TextReader input, TextWriter output)
{
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        output.WriteLine("WizPizza order builder. Type 'menu' to see the menu, 'quit' to exit.");

        string? line;
        while ((line = await input.ReadLineAsync(cancellationToken)) is not null)
        {
            var command = line.Trim().ToLowerInvariant();
            if (command.Length == 0) continue;
            if (command == "quit") break;

            if (command == "menu") await ShowMenuAsync(cancellationToken);
            else output.WriteLine($"Unknown command: {command}");
        }
    }

    private async Task ShowMenuAsync(CancellationToken cancellationToken)
    {
        MenuResponse menu;
        try
        {
            menu = await api.GetMenuAsync(cancellationToken);
        }
        catch (HttpRequestException)
        {
            output.WriteLine($"Cannot reach the order service at {api.BaseAddress}. Is it running?");
            return;
        }

        output.WriteLine("Sizes:");
        foreach (var size in menu.Sizes)
        {
            output.WriteLine($"  {size.Name,-8} {FormatPrice(size.Price)}");
        }

        output.WriteLine("Toppings:");
        foreach (var topping in menu.Toppings)
        {
            var doubleNote = topping.AllowsDouble ? ", double allowed" : string.Empty;
            output.WriteLine($"  {topping.Name} ({topping.Category}{doubleNote})");
        }
    }

    private static string FormatPrice(decimal price) => "$" + price.ToString("0.00", CultureInfo.InvariantCulture);
}
