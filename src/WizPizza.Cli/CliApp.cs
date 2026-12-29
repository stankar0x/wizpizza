using System.Globalization;
using WizPizza.ApiClient;
using WizPizza.Contracts;

namespace WizPizza.Cli;

// The interactive order builder. Reads commands from input and writes to output, so a test can script a session.
// The order is held here as the customer builds it; every change is priced by the service before it is kept.
public sealed class CliApp(OrderServiceClient api, TextReader input, TextWriter output)
{
    private List<LineItemDto> _order = [];
    private decimal? _lastTotal;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        output.WriteLine("WizPizza order builder. Commands: menu, add, remove, show, quit.");
        output.WriteLine("  add <quantity> <size> [toppings]   e.g. add 2 large double:pepperoni onions");
        output.WriteLine("  remove <line-number>");

        string? line;
        while ((line = await input.ReadLineAsync(cancellationToken)) is not null)
        {
            var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;

            var command = parts[0].ToLowerInvariant();
            var args = parts[1..];

            switch (command)
            {
                case "quit":
                    return;
                case "menu":
                    await ShowMenuAsync(cancellationToken);
                    break;
                case "add":
                    await AddAsync(args, cancellationToken);
                    break;
                case "remove":
                    await RemoveAsync(args, cancellationToken);
                    break;
                case "show":
                    await ShowOrderAsync(cancellationToken);
                    break;
                default:
                    output.WriteLine($"Unknown command: {command}");
                    break;
            }
        }
    }

    private async Task AddAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length < 2)
        {
            output.WriteLine("Usage: add <quantity> <size> [toppings]");
            return;
        }

        if (!int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var quantity))
        {
            output.WriteLine("Quantity must be a whole number.");
            return;
        }

        var toppings = args[2..].Select(ParseTopping).ToList();
        var line = new LineItemDto(args[1].ToLowerInvariant(), quantity, toppings);
        await QuoteAndKeepAsync([.. _order, line], cancellationToken);
    }

    private async Task RemoveAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length != 1 || !int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            output.WriteLine("Usage: remove <line-number>");
            return;
        }

        if (number < 1 || number > _order.Count)
        {
            output.WriteLine($"No line {number}.");
            return;
        }

        var remaining = _order.Where((_, index) => index != number - 1).ToList();
        await QuoteAndKeepAsync(remaining, cancellationToken);
    }

    private async Task ShowOrderAsync(CancellationToken cancellationToken)
    {
        if (_order.Count == 0)
        {
            output.WriteLine("Your order is empty.");
            return;
        }

        await QuoteAndKeepAsync(_order, cancellationToken);
    }

    // Prices the candidate order. If the service accepts it, it becomes the order. If the service refuses it, the
    // order stays as it was. If the service cannot be reached, the change is kept and the last total is marked out of date.
    private async Task QuoteAndKeepAsync(List<LineItemDto> candidate, CancellationToken cancellationToken)
    {
        if (candidate.Count == 0)
        {
            _order = candidate;
            _lastTotal = 0m;
            output.WriteLine("Your order is empty.");
            return;
        }

        try
        {
            var quote = await api.QuoteAsync(new QuoteRequest(candidate), cancellationToken);
            _order = candidate;
            _lastTotal = quote.Subtotal;
            PrintOrder(quote);
        }
        catch (OrderRejectedException ex)
        {
            output.WriteLine("Order not changed:");
            foreach (var error in ex.Errors)
            {
                output.WriteLine($"  {error}");
            }
        }
        catch (HttpRequestException)
        {
            _order = candidate;
            output.WriteLine($"Cannot reach the order service at {api.BaseAddress}. The total is out of date.");
            if (_lastTotal is { } last)
            {
                output.WriteLine($"Last known total before tax and tip: {FormatPrice(last)}");
            }
        }
    }

    private void PrintOrder(QuoteResponse quote)
    {
        output.WriteLine("Order:");
        for (var i = 0; i < quote.Lines.Count; i++)
        {
            output.WriteLine($"  {i + 1}. {quote.Lines[i].Description}  {FormatPrice(quote.Lines[i].LineTotal)}");
        }

        output.WriteLine($"Total before tax and tip: {FormatPrice(quote.Subtotal)}");
    }

    private static ToppingChoiceDto ParseTopping(string token)
    {
        const string doublePrefix = "double:";
        var isDouble = token.StartsWith(doublePrefix, StringComparison.OrdinalIgnoreCase);
        var code = (isDouble ? token[doublePrefix.Length..] : token).ToLowerInvariant();
        return new ToppingChoiceDto(code, isDouble);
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
