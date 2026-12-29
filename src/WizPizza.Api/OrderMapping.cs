using WizPizza.Contracts;
using WizPizza.Domain;

namespace WizPizza.Api;

// Converts placed orders to the wire format. Status names are the words customers see.
public static class OrderMapping
{
    public static SubmitOrderResponse ToSubmitResponse(PlacedOrder order) =>
        new(order.Id, StatusText(order.Status), QuoteMapping.ToResponse(order.Quote));

    public static string StatusText(OrderStatus status) => status switch
    {
        OrderStatus.NotStarted => "Not Started",
        OrderStatus.Started => "Started",
        OrderStatus.ReadyForPickup => "Ready for Pickup",
        OrderStatus.Delivered => "Delivered",
        OrderStatus.Cancelled => "Cancelled",
        _ => status.ToString(),
    };
}
