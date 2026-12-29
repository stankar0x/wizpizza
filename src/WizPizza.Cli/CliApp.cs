using System.Globalization;
using WizPizza.ApiClient;
using WizPizza.Contracts;

namespace WizPizza.Cli;

// The interactive order builder. Reads commands from input and writes to output, so a test can script a session.
// The order and tip are held here as the customer builds them; every change is priced by the service before it is kept.
public sealed class CliApp(OrderServiceClient api, TextReader input, TextWriter output)
{
    private List<LineItemDto> _order = [];
    private TipDto _tip = new("none", 0m);
    private string? _promo;
    private decimal? _lastTotal;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        output.WriteLine("WizPizza order builder. Commands: menu, add, remove, tip, show, quit.");
        output.WriteLine("  add <quantity> <size> [toppings]   e.g. add 2 large double:pepperoni onions");
        output.WriteLine("  remove <line-number>");
        output.WriteLine("  tip $<amount> | tip <percent>% | tip none");
        output.WriteLine("  promo <code> | promo none");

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
                case "tip":
                    await TipAsync(args, cancellationToken);
                    break;
                case "promo":
                    await PromoAsync(args, cancellationToken);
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
        await QuoteAndKeepAsync([.. _order, line], _tip, _promo, cancellationToken);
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
        await QuoteAndKeepAsync(remaining, _tip, _promo, cancellationToken);
    }

    private async Task PromoAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length != 1)
        {
            output.WriteLine("Usage: promo <code> | promo none");
            return;
        }

        var code = args[0].Trim().ToUpperInvariant();
        var promo = code == "NONE" ? null : code;

        if (promo is not null && _promo is not null && _promo != promo)
        {
            output.WriteLine($"Only one promo code per order. Remove {_promo} with 'promo none' first.");
            return;
        }

        if (_order.Count == 0)
        {
            _promo = promo;
            output.WriteLine(promo is null
                ? "Promo removed."
                : $"Promo {promo} set. Add pizzas to see the total.");
            return;
        }

        await QuoteAndKeepAsync(_order, _tip, promo, cancellationToken);
    }

    private async Task TipAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length != 1)
        {
            output.WriteLine("Usage: tip $<amount> | tip <percent>% | tip none");
            return;
        }

        var tip = ParseTip(args[0]);
        if (tip is null)
        {
            output.WriteLine("Tip must be like $2.50, 15%, or none.");
            return;
        }

        if (_order.Count == 0)
        {
            _tip = tip;
            output.WriteLine($"Tip set to {DescribeTip(tip)}. Add pizzas to see the total.");
            return;
        }

        await QuoteAndKeepAsync(_order, tip, _promo, cancellationToken);
    }

    private async Task ShowOrderAsync(CancellationToken cancellationToken)
    {
        if (_order.Count == 0)
        {
            output.WriteLine("Your order is empty.");
            return;
        }

        await QuoteAndKeepAsync(_order, _tip, _promo, cancellationToken);
    }

    // Prices the candidate order with the candidate tip and promo. If the service accepts them, they become the order.
    // If it refuses them, nothing changes. If it cannot be reached, the change is kept and the last total is marked out of date.
    private async Task QuoteAndKeepAsync(List<LineItemDto> candidate, TipDto tip, string? promo, CancellationToken cancellationToken)
    {
        if (candidate.Count == 0)
        {
            _order = candidate;
            _promo = promo;
            _lastTotal = 0m;
            output.WriteLine("Your order is empty.");
            return;
        }

        try
        {
            var quote = await api.QuoteAsync(new QuoteRequest(candidate, tip, promo), cancellationToken);
            _order = candidate;
            _tip = tip;
            _promo = promo;
            _lastTotal = quote.Total;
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
            _tip = tip;
            _promo = promo;
            output.WriteLine($"Cannot reach the order service at {api.BaseAddress}. The total is out of date.");
            if (_lastTotal is { } last)
            {
                output.WriteLine($"Last known total: {FormatPrice(last)}");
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

        output.WriteLine($"Subtotal: {FormatPrice(quote.Subtotal)}");
        if (quote.Discount > 0)
        {
            output.WriteLine($"Discount ({quote.PromoCode}): -{FormatPrice(quote.Discount)}");
        }

        if (quote.PromoNotice is not null)
        {
            output.WriteLine($"Note: {quote.PromoNotice}");
        }

        output.WriteLine($"Tax: {FormatPrice(quote.Tax)}");
        output.WriteLine($"Tip: {FormatPrice(quote.Tip)}");
        output.WriteLine($"Total: {FormatPrice(quote.Total)}");
    }

    private static ToppingChoiceDto ParseTopping(string token)
    {
        const string doublePrefix = "double:";
        var isDouble = token.StartsWith(doublePrefix, StringComparison.OrdinalIgnoreCase);
        var code = (isDouble ? token[doublePrefix.Length..] : token).ToLowerInvariant();
        return new ToppingChoiceDto(code, isDouble);
    }

    // "$2.50" is dollars, "15%" is a percentage of the bill, "none" removes the tip. Anything else is not a tip.
    private static TipDto? ParseTip(string token)
    {
        var text = token.ToLowerInvariant();
        if (text == "none") return new TipDto("none", 0m);

        if (text.StartsWith('$') && TryDecimal(text[1..], out var dollars))
        {
            return new TipDto("dollars", dollars);
        }

        if (text.EndsWith('%') && TryDecimal(text[..^1], out var percent))
        {
            return new TipDto("percent", percent);
        }

        return null;
    }

    private static bool TryDecimal(string text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);

    private static string DescribeTip(TipDto tip) => tip.Type switch
    {
        "dollars" => FormatPrice(tip.Amount),
        "percent" => $"{tip.Amount.ToString(CultureInfo.InvariantCulture)}%",
        _ => "none",
    };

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
