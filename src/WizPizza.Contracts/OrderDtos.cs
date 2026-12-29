namespace WizPizza.Contracts;

// Wire format for POST /quotes. A client sends the whole order each time it asks for a price.
public sealed record QuoteRequest(IReadOnlyList<LineItemDto>? Lines);

public sealed record LineItemDto(string Size, int Quantity, IReadOnlyList<ToppingChoiceDto>? Toppings);

public sealed record ToppingChoiceDto(string Topping, bool Double);

public sealed record QuoteResponse(decimal Subtotal, IReadOnlyList<QuotedLineDto> Lines);

public sealed record QuotedLineDto(string Description, decimal LineTotal);

// Body of a 400 response: every problem with the order, each as a message for the customer.
public sealed record ErrorResponse(IReadOnlyList<string> Errors);
