using WizPizza.Domain;

namespace WizPizza.Application;

// Storage for placed orders (ADR-0008). Each idempotency key maps to at most one order.
public interface IOrderRepository
{
    Task<PlacedOrder?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    // Stores the order only if its key is new. Returns false when another order already holds the key.
    Task<bool> AddIfNewKeyAsync(PlacedOrder order, CancellationToken cancellationToken = default);

    Task<PlacedOrder?> FindAsync(string orderId, CancellationToken cancellationToken = default);

    // Orders the kitchen can still move: not yet delivered and not cancelled.
    Task<IReadOnlyList<PlacedOrder>> FindOpenAsync(CancellationToken cancellationToken = default);

    // Replaces the stored order only if it is still at expectedVersion. Returns false when it has changed since it was read.
    Task<bool> TryReplaceAsync(PlacedOrder order, int expectedVersion, CancellationToken cancellationToken = default);
}
