namespace WizPizza.Domain;

// Where an order is in the kitchen. Status only moves forward (ADR-0008); Cancelled is reachable only from NotStarted.
public enum OrderStatus
{
    NotStarted,
    Started,
    ReadyForPickup,
    Delivered,
    Cancelled,
}

// An order the service has accepted. Quote is the price fixed at submission (ADR-0002, ADR-0008).
// Fingerprint identifies the contents, so a retry with the same key can be told apart from a different order.
// Version goes up with each change, so a stale update can be refused.
public sealed record PlacedOrder(
    string Id,
    string IdempotencyKey,
    string Fingerprint,
    IReadOnlyList<LineItem> Lines,
    Tip Tip,
    string? PromoCode,
    OrderQuote Quote,
    OrderStatus Status,
    int Version);
