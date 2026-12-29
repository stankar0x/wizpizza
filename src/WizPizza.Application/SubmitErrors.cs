using WizPizza.Domain;

namespace WizPizza.Application;

// The same Idempotency-Key was used before for different contents.
public sealed class IdempotencyKeyConflictException()
    : Exception("Idempotency-Key was already used for a different order.");

// The price is not what the customer confirmed. Quote is the current price, so the customer can review it and send again.
public sealed class PriceChangedException(OrderQuote quote)
    : Exception("The price changed.")
{
    public OrderQuote Quote { get; } = quote;
}
