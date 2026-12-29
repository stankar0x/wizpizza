using WizPizza.Domain;

namespace WizPizza.Domain.Tests;

// The seed menu's prices and tiers, built in code so the domain tests need no files.
public static class Menus
{
    public static readonly Menu Standard = new(
        Sizes:
        [
            new Size("small", "Small", 5.00m),
            new Size("medium", "Medium", 7.00m),
            new Size("large", "Large", 12.00m),
        ],
        ToppingCategories:
        [
            new ToppingCategory("basic", "Basic", 8m),
            new ToppingCategory("premium", "Premium", 11m),
        ],
        Toppings:
        [
            new Topping("pepperoni", "Pepperoni", "basic", true),
            new Topping("sausage", "Sausage", "basic", true),
            new Topping("extra-cheese", "Extra cheese", "basic", true),
            new Topping("onions", "Onions", "basic", false),
            new Topping("mushrooms", "Mushrooms", "basic", true),
            new Topping("bacon", "Bacon", "premium", true),
            new Topping("chicken", "Chicken", "premium", true),
            new Topping("garlic", "Garlic", "premium", false),
            new Topping("pineapple", "Pineapple", "premium", false),
        ],
        TaxRatePercent: 6.5m,
        Promos:
        [
            new Promo("ILOVEPIZZA", PromoKind.PercentOff, 10m, null),
            new Promo("SAVE5", PromoKind.AmountOffOverSubtotal, 5m, 20m),
        ]);
}
