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

// Wire format for POST /orders. ExpectedTotal is the total the customer confirmed; the service refuses the order if it differs.
// The Idempotency-Key header identifies the submission, so a retry returns the same order (ADR-0008).
public sealed record SubmitOrderRequest(
    IReadOnlyList<LineItemDto>? Lines,
    TipDto? Tip,
    string? PromoCode,
    decimal ExpectedTotal);

// The order as it is now, returned by every order endpoint. Version is what a change must quote back (ADR-0008).
// Lines, Tip and PromoCode are what the customer ordered, so a client can load the order to change it.
public sealed record OrderResponse(
    string OrderId,
    string Status,
    int Version,
    QuoteResponse Quote,
    IReadOnlyList<LineItemDto> Lines,
    TipDto Tip,
    string? PromoCode);

// Wire format for PUT /orders/{id}. Version is the version the change is based on; ExpectedTotal is the total the customer confirmed.
public sealed record UpdateOrderRequest(
    int Version,
    IReadOnlyList<LineItemDto>? Lines,
    TipDto? Tip,
    string? PromoCode,
    decimal ExpectedTotal);

// Body of a 409 response. Quote is present when the price changed, so the customer can review the new total.
public sealed record ConflictResponse(IReadOnlyList<string> Errors, QuoteResponse? Quote);
