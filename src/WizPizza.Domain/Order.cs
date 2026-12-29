namespace WizPizza.Domain;

// One topping on a pizza. Double means two portions, charged at twice the topping price (ADR-0006).
public sealed record ToppingChoice(string ToppingCode, bool Double);

// One line of an order: some pizzas of one size with the same toppings.
public sealed record LineItem(string SizeCode, int Quantity, IReadOnlyList<ToppingChoice> Toppings);

// A priced line. LineTotal is the amount the customer sees, already rounded to cents (ADR-0003).
public sealed record QuotedLine(string Description, decimal LineTotal);

public enum TipKind
{
    None,
    Dollars,
    Percent,
}

// A tip as the customer entered it: an amount of dollars, or a percentage of the bill (ADR-0004).
public sealed record Tip(TipKind Kind, decimal Amount)
{
    public static readonly Tip None = new(TipKind.None, 0m);
}

// The priced order. Subtotal is the sum of the shown line totals, so the receipt adds up.
// Total is Subtotal - Discount + Tax + TipAmount, each already rounded.
// PromoCode is the code that gave the discount, or null. PromoNotice explains a code that is on the order but gives nothing.
public sealed record OrderQuote(
    IReadOnlyList<QuotedLine> Lines,
    decimal Subtotal,
    decimal Discount,
    decimal Tax,
    decimal TipAmount,
    decimal Total,
    string? PromoCode,
    string? PromoNotice);

// Limits that are fixed rules for the restaurant (ADR-0006, ADR-0004). Menu data cannot change them.
public static class OrderRules
{
    public const int MaxPizzas = 50;
    public const int MaxToppingPortionsPerPizza = 20;
    public const decimal MaxTipDollars = 500m;
    public const decimal MaxTipPercent = 100m;
}

// Raised when an order breaks a rule. Errors lists every problem found, each with a message for the customer.
public sealed class InvalidOrderException(IReadOnlyList<string> errors)
    : Exception(string.Join(" ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
