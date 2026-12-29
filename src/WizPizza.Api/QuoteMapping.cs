using WizPizza.Contracts;
using WizPizza.Domain;

namespace WizPizza.Api;

// Converts between the wire format and domain types for quotes.
public static class QuoteMapping
{
    public static IReadOnlyList<LineItem> ToLines(IReadOnlyList<LineItemDto>? lines) =>
        (lines ?? [])
            .Select(line => new LineItem(
                line.Size,
                line.Quantity,
                (line.Toppings ?? []).Select(t => new ToppingChoice(t.Topping, t.Double)).ToList()))
            .ToList();

    public static Tip ToTip(TipDto? tip) => tip?.Type?.ToLowerInvariant() switch
    {
        null or "none" => Tip.None,
        "dollars" => new Tip(TipKind.Dollars, tip.Amount),
        "percent" => new Tip(TipKind.Percent, tip.Amount),
        _ => throw new InvalidOrderException(["Tip type must be dollars, percent or none."]),
    };

    public static QuoteResponse ToResponse(OrderQuote quote) => new(
        quote.Subtotal,
        quote.Tax,
        quote.TipAmount,
        quote.Total,
        quote.Lines.Select(line => new QuotedLineDto(line.Description, line.LineTotal)).ToList(),
        quote.Discount,
        quote.PromoCode,
        quote.PromoNotice);
}
