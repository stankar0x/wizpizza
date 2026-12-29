namespace WizPizza.Domain;

// A size a pizza can be ordered in. Its price is data (ADR-0007), never a constant in code.
public sealed record Size(string Code, string Name, decimal Price);

// A tier of toppings, priced as a percentage of the base pizza price (ADR-0002, brief pricing rules).
public sealed record ToppingCategory(string Code, string Name, decimal PercentOfBasePrice);

// A topping. AllowsDouble is a per-topping setting (ADR-0006).
public sealed record Topping(string Code, string Name, string CategoryCode, bool AllowsDouble);

// The whole menu as stored. Order matches the seed file so the menu displays in a stable order.
// TaxRatePercent is menu data too (ADR-0004, ADR-0007), so a tax change is a seed change.
public sealed record Menu(
    IReadOnlyList<Size> Sizes,
    IReadOnlyList<ToppingCategory> ToppingCategories,
    IReadOnlyList<Topping> Toppings,
    decimal TaxRatePercent);
