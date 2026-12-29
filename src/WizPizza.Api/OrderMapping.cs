using WizPizza.Contracts;
using WizPizza.Domain;

namespace WizPizza.Api;

// Converts placed orders to the wire format. Status names are the words customers see.
public static class OrderMapping
{
    public static OrderResponse ToResponse(PlacedOrder order) => new(
        order.Id,
        StatusText(order.Status),
        order.Version,
        QuoteMapping.ToResponse(order.Quote),
        order.Lines.Select(ToLineDto).ToList(),
        ToTipDto(order.Tip),
        order.PromoCode);

    private static LineItemDto ToLineDto(LineItem line) => new(
        line.SizeCode,
        line.Quantity,
        line.Toppings.Select(t => new ToppingChoiceDto(t.ToppingCode, t.Double)).ToList());

    private static TipDto ToTipDto(Tip tip) => new(
        tip.Kind switch
        {
            TipKind.Dollars => "dollars",
            TipKind.Percent => "percent",
            _ => "none",
        },
        tip.Amount);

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
