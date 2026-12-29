using WizPizza.Domain;

namespace WizPizza.Application;

// Reads and moves placed orders (slice 6; ADR-0008, ADR-0009). Every write is a conditional replace on the version it read,
// so when a cancel and a kitchen advance race, only one is written. The other reads the order again and is judged afresh.
public sealed class ManageOrder(IOrderRepository orders, QuoteOrder quoteOrder)
{
    private const int MaxAttempts = 5;

    public async Task<PlacedOrder> GetAsync(string orderId, CancellationToken cancellationToken = default) =>
        await orders.FindAsync(orderId, cancellationToken) ?? throw new OrderNotFoundException(orderId);

    // The customer changes the order as they last saw it: its version and the total they confirmed. The whole order is re-priced.
    public async Task<PlacedOrder> UpdateAsync(
        string orderId,
        int version,
        IReadOnlyList<LineItem> lines,
        Tip tip,
        string? promoCode,
        decimal expectedTotal,
        CancellationToken cancellationToken = default)
    {
        var current = await GetAsync(orderId, cancellationToken);
        if (!OrderLifecycle.CanBeChanged(current.Status))
        {
            throw new OrderStateException("Only orders that have not started can be changed.");
        }

        if (current.Version != version)
        {
            throw new OrderChangedException();
        }

        if (lines.Count == 0)
        {
            throw new InvalidOrderException(["An order needs at least one pizza before it can be sent."]);
        }

        var quote = await quoteOrder.ExecuteAsync(lines, tip, promoCode, cancellationToken);
        if (quote.Total != expectedTotal)
        {
            throw new PriceChangedException(quote);
        }

        var updated = current with
        {
            Lines = lines,
            Tip = tip,
            PromoCode = NormalizePromo(promoCode),
            Quote = quote,
            Version = current.Version + 1,
        };

        if (!await orders.TryReplaceAsync(updated, current.Version, cancellationToken))
        {
            throw new OrderChangedException();
        }

        return updated;
    }

    public Task<PlacedOrder> CancelAsync(string orderId, CancellationToken cancellationToken = default) =>
        ChangeAsync(orderId, order =>
        {
            // Cancelling an order that is already cancelled succeeds without writing anything.
            if (order.Status == OrderStatus.Cancelled) return null;

            if (!OrderLifecycle.CanBeChanged(order.Status))
            {
                throw new OrderStateException("Only orders that have not started can be cancelled.");
            }

            return order with { Status = OrderStatus.Cancelled, Version = order.Version + 1 };
        }, cancellationToken);

    public Task<PlacedOrder> AdvanceAsync(string orderId, CancellationToken cancellationToken = default) =>
        ChangeAsync(orderId, order =>
        {
            if (!OrderLifecycle.CanAdvance(order.Status))
            {
                throw new OrderStateException($"This order is {order.Status} and cannot be advanced.");
            }

            return order with { Status = OrderLifecycle.Advance(order.Status), Version = order.Version + 1 };
        }, cancellationToken);

    // Reads the order, decides the change from what it reads, and writes it only if nothing changed in between.
    // A null change means nothing needs writing. A lost race reads the order again and decides again.
    private async Task<PlacedOrder> ChangeAsync(string orderId, Func<PlacedOrder, PlacedOrder?> change, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            var current = await GetAsync(orderId, cancellationToken);
            var changed = change(current);
            if (changed is null)
            {
                return current;
            }

            if (await orders.TryReplaceAsync(changed, current.Version, cancellationToken))
            {
                return changed;
            }
        }

        throw new OrderChangedException();
    }

    private static string? NormalizePromo(string? promoCode) =>
        promoCode is null ? null : promoCode.Trim().ToUpperInvariant();
}
