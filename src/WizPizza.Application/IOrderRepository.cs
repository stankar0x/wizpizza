using WizPizza.Domain;

namespace WizPizza.Application;

// Storage for placed orders (ADR-0008). Each idempotency key maps to at most one order.
public interface IOrderRepository
{
    Task<PlacedOrder?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    // Stores the order only if its key is new. Returns false when another order already holds the key.
    Task<bool> AddIfNewKeyAsync(PlacedOrder order, CancellationToken cancellationToken = default);
}
