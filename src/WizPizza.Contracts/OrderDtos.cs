namespace WizPizza.Contracts;

// Wire format for POST /quotes. A client sends the whole order, and its tip, each time it asks for a price.
// PromoCode is one code, or null for none. Only one code can be sent, so an order holds at most one promo (ADR-0005).
public sealed record QuoteRequest(IReadOnlyList<LineItemDto>? Lines, TipDto? Tip = null, string? PromoCode = null);

public sealed record LineItemDto(string Size, int Quantity, IReadOnlyList<ToppingChoiceDto>? Toppings);

public sealed record ToppingChoiceDto(string Topping, bool Double);

// Type is "dollars", "percent" or "none". Amount is dollars, or a percentage of the bill.
public sealed record TipDto(string Type, decimal Amount);

// PromoCode is the code that gave the discount, or null. PromoNotice explains a code that is on the order but gives nothing.
public sealed record QuoteResponse(
    decimal Subtotal,
    decimal Tax,
    decimal Tip,
    decimal Total,
    IReadOnlyList<QuotedLineDto> Lines,
    decimal Discount = 0m,
    string? PromoCode = null,
    string? PromoNotice = null);

public sealed record QuotedLineDto(string Description, decimal LineTotal);

// Body of a 400 response: every problem with the order, each as a message for the customer.
public sealed record ErrorResponse(IReadOnlyList<string> Errors);
