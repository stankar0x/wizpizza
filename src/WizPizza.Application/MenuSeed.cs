using WizPizza.Domain;

namespace WizPizza.Application;

// A validated menu seed, ready to be written. Created only after validation succeeds.
public sealed record MenuSeed(
    int Version,
    decimal TaxRatePercent,
    IReadOnlyList<Size> Sizes,
    IReadOnlyList<ToppingCategory> ToppingCategories,
    IReadOnlyList<Topping> Toppings,
    IReadOnlyList<Promo> Promos);
