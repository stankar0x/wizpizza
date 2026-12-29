using WizPizza.Domain;

namespace WizPizza.Application;

// Use case: price an order against the current menu. Read-only; nothing is stored (ADR-0002).
public sealed class QuoteOrder(IMenuRepository menus)
{
    public async Task<OrderQuote> ExecuteAsync(IReadOnlyList<LineItem> lines, CancellationToken cancellationToken = default)
    {
        var menu = await menus.GetMenuAsync(cancellationToken);
        return OrderPricer.Quote(menu, lines);
    }
}
