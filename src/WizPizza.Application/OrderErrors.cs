namespace WizPizza.Application;

// No order has this id.
public sealed class OrderNotFoundException(string orderId)
    : Exception($"Order {orderId} was not found.");

// The order's state does not allow the change (for example, it has started). The message is for the customer.
public sealed class OrderStateException(string message) : Exception(message);

// The order was changed by someone else after the customer loaded it. The customer must reload and try again.
public sealed class OrderChangedException()
    : Exception("The order changed since you loaded it. Reload it and try again.");
