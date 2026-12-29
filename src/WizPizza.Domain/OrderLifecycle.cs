namespace WizPizza.Domain;

// The kitchen's rules for an order (ADR-0008, ADR-0009). Status moves forward one step at a time.
// Cancelled is reachable only from Not Started, and only an order that has not started can be changed.
public static class OrderLifecycle
{
    public static bool CanAdvance(OrderStatus status) =>
        status is OrderStatus.NotStarted or OrderStatus.Started or OrderStatus.ReadyForPickup;

    public static OrderStatus Advance(OrderStatus status) => status switch
    {
        OrderStatus.NotStarted => OrderStatus.Started,
        OrderStatus.Started => OrderStatus.ReadyForPickup,
        OrderStatus.ReadyForPickup => OrderStatus.Delivered,
        _ => throw new InvalidOperationException($"An order with status {status} cannot be advanced."),
    };

    public static bool CanBeChanged(OrderStatus status) => status == OrderStatus.NotStarted;
}
