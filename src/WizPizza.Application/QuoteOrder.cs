using WizPizza.Domain;

namespace WizPizza.Application;

// Use case: price an order, with its tip and promo code, against the current menu. Read-only; nothing is stored (ADR-0002).
public sealed class QuoteOrder(IMenuRepository menus)
{
    public async Task<OrderQuote> ExecuteAsync(
        IReadOnlyList<LineItem> lines,
        Tip tip,
        string? promoCode,
        CancellationToken cancellationToken = default)
    {
        var menu = await menus.GetMenuAsync(cancellationToken);
        return OrderPricer.Quote(menu, lines, tip, promoCode);
    }
}
