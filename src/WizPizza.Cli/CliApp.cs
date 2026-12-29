using System.Globalization;
using WizPizza.ApiClient;
using WizPizza.Contracts;

namespace WizPizza.Cli;

// The interactive order builder. Reads commands from input and writes to output, so a test can script a session.
// The order and tip are held here as the customer builds them; every change is priced by the service before it is kept.
public sealed class CliApp(OrderServiceClient api, TextReader input, TextWriter output, IOrderStateStore? store = null)
{
    private readonly IOrderStateStore _store = store ?? new NullOrderStateStore();

    private List<LineItemDto> _order = [];
    private TipDto _tip = new("none", 0m);
    private string? _promo;
    private decimal? _lastTotal;

    // The order number once the service has placed the order. A placed order is changed only through edit and save (slice 6).
    private string? _orderId;

    // The version of the placed order that the next save is based on (ADR-0008).
    private int _version;

    // True while a placed order is loaded with edit. Changes stay here until save sends them.
    private bool _editing;

    // The key for the send in progress. Kept across a timeout so the retry cannot place a second order (ADR-0008).
    private string? _pendingKey;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        output.WriteLine("WizPizza order builder. Commands: menu, add, remove, tip, show, quit.");
        output.WriteLine("  add <quantity> <size> [toppings]   e.g. add 2 large double:pepperoni onions");
        output.WriteLine("  remove <line-number>");
        output.WriteLine("  tip $<amount> | tip <percent>% | tip none");
        output.WriteLine("  promo <code> | promo none");
        output.WriteLine("  promos | promos enable <code> | promos disable <code>");
        output.WriteLine("  send");
        output.WriteLine("  status <order-id> | edit <order-id> | save | cancel <order-id>");
        output.WriteLine("  kitchen advance <order-id>");

        await ResumeAsync(cancellationToken);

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
                case "promos":
                    await PromosAsync(args, cancellationToken);
                    break;
                case "send":
                    await SendAsync(cancellationToken);
                    break;
                case "show":
                    await ShowOrderAsync(cancellationToken);
                    break;
                case "status":
                    await StatusAsync(args, cancellationToken);
                    break;
                case "edit":
                    await EditAsync(args, cancellationToken);
                    break;
                case "save":
                    await SaveAsync(cancellationToken);
                    break;
                case "cancel":
                    await CancelAsync(args, cancellationToken);
                    break;
                case "kitchen":
                    await KitchenAsync(args, cancellationToken);
                    break;
                default:
                    output.WriteLine($"Unknown command: {command}");
                    break;
            }
        }
    }

    private async Task AddAsync(string[] args, CancellationToken cancellationToken)
    {
        if (RefuseIfSent()) return;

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
        if (RefuseIfSent()) return;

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
        if (RefuseIfSent()) return;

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
        if (RefuseIfSent()) return;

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

    private bool RefuseIfSent()
    {
        if (_orderId is null || _editing) return false;
        output.WriteLine($"This order has already been sent as {_orderId}. Use 'edit {_orderId}' to change it.");
        return true;
    }

    private async Task StatusAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length != 1)
        {
            output.WriteLine("Usage: status <order-id>");
            return;
        }

        try
        {
            var order = await api.GetOrderAsync(args[0], cancellationToken);
            output.WriteLine($"Order {order.OrderId} is {order.Status}.");
            PrintOrder(order.Quote);
        }
        catch (OrderRejectedException ex)
        {
            PrintRefusal(ex.Errors);
        }
        catch (HttpRequestException)
        {
            PrintUnreachable();
        }
    }

    // Loads a placed order that has not started, so add, remove, tip and promo can change it. Nothing is saved until save.
    private async Task EditAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length != 1)
        {
            output.WriteLine("Usage: edit <order-id>");
            return;
        }

        try
        {
            var order = await api.GetOrderAsync(args[0], cancellationToken);
            if (order.Status != "Not Started")
            {
                output.WriteLine($"Order {order.OrderId} is {order.Status} and cannot be changed.");
                return;
            }

            _order = order.Lines.ToList();
            _tip = order.Tip;
            _promo = order.PromoCode;
            _orderId = order.OrderId;
            _version = order.Version;
            _lastTotal = order.Quote.Total;
            _pendingKey = null;
            _editing = true;
            output.WriteLine($"Editing order {order.OrderId}. Changes are kept here until you type save.");
            SaveState(); // a placed order is not a draft, so the saved draft is cleared
            PrintOrder(order.Quote);
        }
        catch (OrderRejectedException ex)
        {
            PrintRefusal(ex.Errors);
        }
        catch (HttpRequestException)
        {
            PrintUnreachable();
        }
    }

    // Sends the changes to the loaded order, based on the version and total the customer last saw.
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        if (!_editing || _orderId is null)
        {
            output.WriteLine("Nothing to save. Use edit <id> to change a placed order.");
            return;
        }

        try
        {
            var order = await api.UpdateOrderAsync(
                _orderId,
                new UpdateOrderRequest(_version, _order, _tip, _promo, _lastTotal ?? 0m),
                cancellationToken);
            _version = order.Version;
            _lastTotal = order.Quote.Total;
            output.WriteLine($"Order {order.OrderId} saved.");
            PrintOrder(order.Quote);
        }
        catch (OrderConflictException ex) when (ex.Quote is { } quote)
        {
            // The price moved. Saving again confirms the new total.
            _lastTotal = quote.Total;
            output.WriteLine("The price changed. Review the new total, then save again to confirm it.");
            PrintOrder(quote);
        }
        catch (OrderConflictException ex)
        {
            PrintRefusal(ex.Errors);
        }
        catch (OrderRejectedException ex)
        {
            PrintRefusal(ex.Errors);
        }
        catch (HttpRequestException)
        {
            PrintUnreachable();
        }
    }

    private async Task CancelAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length != 1)
        {
            output.WriteLine("Usage: cancel <order-id>");
            return;
        }

        try
        {
            var order = await api.CancelOrderAsync(args[0], cancellationToken);
            if (order.OrderId == _orderId) _editing = false;
            output.WriteLine($"Order {order.OrderId} is cancelled.");
        }
        catch (OrderConflictException ex)
        {
            PrintRefusal(ex.Errors);
        }
        catch (OrderRejectedException ex)
        {
            PrintRefusal(ex.Errors);
        }
        catch (HttpRequestException)
        {
            PrintUnreachable();
        }
    }

    private async Task KitchenAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length != 2 || args[0].ToLowerInvariant() != "advance")
        {
            output.WriteLine("Usage: kitchen advance <order-id>");
            return;
        }

        try
        {
            var order = await api.AdvanceOrderAsync(args[1], cancellationToken);
            output.WriteLine($"Order {order.OrderId} is now {order.Status}.");
        }
        catch (OrderConflictException ex)
        {
            PrintRefusal(ex.Errors);
        }
        catch (OrderRejectedException ex)
        {
            PrintRefusal(ex.Errors);
        }
        catch (HttpRequestException)
        {
            PrintUnreachable();
        }
    }

    private void PrintRefusal(IReadOnlyList<string> errors)
    {
        foreach (var error in errors)
        {
            output.WriteLine($"  {error}");
        }
    }

    private void PrintUnreachable() =>
        output.WriteLine($"Cannot reach the order service at {api.BaseAddress}.");

    private async Task SendAsync(CancellationToken cancellationToken)
    {
        if (_orderId is not null)
        {
            output.WriteLine($"This order has already been sent as {_orderId}.");
            return;
        }

        if (_order.Count == 0)
        {
            output.WriteLine("Your order is empty.");
            return;
        }

        if (_lastTotal is not { } expectedTotal)
        {
            output.WriteLine("There is no price yet. Add a pizza first.");
            return;
        }

        _pendingKey ??= Guid.NewGuid().ToString("N");
        SaveState(); // the key is kept before the request goes out, so a restart can resend it (slice 8)
        try
        {
            var placed = await api.SubmitOrderAsync(new SubmitOrderRequest(_order, _tip, _promo, expectedTotal), _pendingKey, cancellationToken);
            _orderId = placed.OrderId;
            _pendingKey = null;
            output.WriteLine($"Order sent. Your order number is {placed.OrderId}. Status: {placed.Status}.");
        }
        catch (OrderConflictException ex) when (ex.Quote is { } quote)
        {
            // The price moved. The key stays, so sending again confirms the new total without a second order.
            _lastTotal = quote.Total;
            output.WriteLine("The price changed. Review the new total, then send again to confirm it.");
            PrintOrder(quote);
        }
        catch (OrderConflictException ex)
        {
            _pendingKey = null;
            PrintErrors(ex.Errors);
        }
        catch (OrderRejectedException ex)
        {
            _pendingKey = null;
            PrintErrors(ex.Errors);
        }
        catch (HttpRequestException)
        {
            output.WriteLine($"Cannot reach the order service at {api.BaseAddress}. Send again to retry; the order will not be duplicated.");
        }

        SaveState();
    }

    // Slice 8: picks up the order saved by an earlier session. An unconfirmed send is offered again with its saved key (ADR-0008).
    private async Task ResumeAsync(CancellationToken cancellationToken)
    {
        var saved = _store.Load();
        if (saved is null || saved.Lines.Count == 0) return;

        _order = saved.Lines.ToList();
        _tip = saved.Tip;
        _promo = saved.Promo;
        _lastTotal = saved.LastTotal;
        _pendingKey = saved.PendingKey;

        try
        {
            var quote = await api.QuoteAsync(new QuoteRequest(_order, _tip, _promo), cancellationToken);
            output.WriteLine("Loaded your order from an earlier session.");
            PrintOrder(quote);

            if (_pendingKey is null)
            {
                _lastTotal = quote.Total;
                SaveState();
                return;
            }

            if (quote.Total != _lastTotal)
            {
                output.WriteLine("The price has changed since you started this order.");
            }

            // The customer confirms the total as it is shown now, not the one saved earlier.
            _lastTotal = quote.Total;
            SaveState();
            output.WriteLine("This order was not confirmed as sent. Send it now? (yes/no)");
            var answer = await input.ReadLineAsync(cancellationToken);
            var confirmed = answer?.Trim().ToLowerInvariant() is "yes" or "y";
            if (confirmed)
            {
                await SendAsync(cancellationToken);
            }
            else
            {
                output.WriteLine("Not sent. Type send to place it later.");
            }
        }
        catch (HttpRequestException)
        {
            output.WriteLine($"Loaded your order from an earlier session. Cannot reach the order service at {api.BaseAddress}; the total is out of date.");
        }
    }

    // Keeps the builder's order on disk after each change. A placed order is not a draft, so nothing is kept for it.
    private void SaveState()
    {
        if (_orderId is not null || (_order.Count == 0 && _pendingKey is null))
        {
            _store.Clear();
            return;
        }

        _store.Save(new OrderState(_order, _tip, _promo, _lastTotal, _pendingKey));
    }

    private void PrintErrors(IReadOnlyList<string> errors)
    {
        output.WriteLine("Order not sent:");
        foreach (var error in errors)
        {
            output.WriteLine($"  {error}");
        }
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
            SaveState();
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
            _pendingKey = null; // the order changed, so an earlier send key no longer describes it
            SaveState();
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
            SaveState();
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

    // ADR-0013: `promos` lists codes; `promos enable <code>` and `promos disable <code>` change one.
    private async Task PromosAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length == 0)
        {
            try
            {
                foreach (var promo in await api.GetPromosAsync(cancellationToken))
                {
                    output.WriteLine($"  {promo.Code}  {(promo.Active ? "active" : "expired")}");
                }
            }
            catch (HttpRequestException)
            {
                output.WriteLine($"Cannot reach the order service at {api.BaseAddress}. Is it running?");
            }
            return;
        }

        var action = args[0].ToLowerInvariant();
        if (args.Length != 2 || action is not ("enable" or "disable"))
        {
            output.WriteLine("Usage: promos enable <code> | promos disable <code>");
            return;
        }

        var active = action == "enable";
        try
        {
            var status = await api.SetPromoActiveAsync(args[1].ToUpperInvariant(), active, cancellationToken);
            output.WriteLine($"{status.Code} is now {(status.Active ? "active" : "expired")}.");
        }
        catch (OrderRejectedException ex)
        {
            output.WriteLine(string.Join(Environment.NewLine, ex.Errors));
        }
        catch (HttpRequestException)
        {
            output.WriteLine($"Cannot reach the order service at {api.BaseAddress}. Is it running?");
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
