namespace WizPizza.Domain;

// A size a pizza can be ordered in. Its price is data (ADR-0007), never a constant in code.
public sealed record Size(string Code, string Name, decimal Price);

// A tier of toppings, priced as a percentage of the base pizza price (ADR-0002, brief pricing rules).
public sealed record ToppingCategory(string Code, string Name, decimal PercentOfBasePrice);

// A topping. AllowsDouble is a per-topping setting (ADR-0006).
public sealed record Topping(string Code, string Name, string CategoryCode, bool AllowsDouble);

// The whole menu as stored. Order matches the seed file so the menu displays in a stable order.
// The kinds of promo the pricing rules know how to apply. A new kind is a new case here; a new code of an existing kind is data.
public enum PromoKind
{
    PercentOff,
    AmountOffOverSubtotal,
}

// A promo code (ADR-0005). Value is a percentage for PercentOff, or dollars for AmountOffOverSubtotal.
// MinimumSubtotal is the pre-discount subtotal the order must be over; it is set only for AmountOffOverSubtotal.
// Active is false for an expired code (ADR-0013); an expired code is refused, not applied.
public sealed record Promo(string Code, PromoKind Kind, decimal Value, decimal? MinimumSubtotal, bool Active = true);

// TaxRatePercent and promos are menu data too (ADR-0004, ADR-0005, ADR-0007), so a change to them is a seed change.
public sealed record Menu(
    IReadOnlyList<Size> Sizes,
    IReadOnlyList<ToppingCategory> ToppingCategories,
    IReadOnlyList<Topping> Toppings,
    decimal TaxRatePercent,
    IReadOnlyList<Promo> Promos);
