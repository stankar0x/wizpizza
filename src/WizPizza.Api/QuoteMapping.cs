using WizPizza.Contracts;
using WizPizza.Domain;

namespace WizPizza.Api;

// Converts between the wire format and domain types for quotes.
public static class QuoteMapping
{
    public static IReadOnlyList<LineItem> ToLines(QuoteRequest request) =>
        (request.Lines ?? [])
            .Select(line => new LineItem(
                line.Size,
                line.Quantity,
                (line.Toppings ?? []).Select(t => new ToppingChoice(t.Topping, t.Double)).ToList()))
            .ToList();

    public static QuoteResponse ToResponse(OrderQuote quote) => new(
        quote.Subtotal,
        quote.Lines.Select(line => new QuotedLineDto(line.Description, line.LineTotal)).ToList());
}
