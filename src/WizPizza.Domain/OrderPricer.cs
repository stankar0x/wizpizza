namespace WizPizza.Domain;

// Prices an order from the menu and enforces the order rules. Pure: no storage, no HTTP (ADR-0002).
public static class OrderPricer
{
    public static OrderQuote Quote(Menu menu, IReadOnlyList<LineItem> lines) => Quote(menu, lines, Tip.None, null);

    public static OrderQuote Quote(Menu menu, IReadOnlyList<LineItem> lines, Tip tip) => Quote(menu, lines, tip, null);

    public static OrderQuote Quote(Menu menu, IReadOnlyList<LineItem> lines, Tip tip, string? promoCode)
    {
        var errors = new List<string>();
        var normalizedPromo = NormalizePromo(promoCode);

        var totalPizzas = lines.Sum(line => line.Quantity);
        if (totalPizzas > OrderRules.MaxPizzas)
        {
            errors.Add($"An order can have at most {OrderRules.MaxPizzas} pizzas; this order has {totalPizzas}.");
        }

        foreach (var line in lines)
        {
            errors.AddRange(ValidateLine(menu, line));
        }

        errors.AddRange(ValidateTip(tip));

        var promo = normalizedPromo is null ? null : menu.Promos.FirstOrDefault(p => p.Code == normalizedPromo);
        if (normalizedPromo is not null && promo is null)
        {
            errors.Add($"Unknown promo code '{normalizedPromo}'.");
        }

        // ADR-0013: an expired code is refused with a clear message, the same way as an unknown one.
        if (promo is { Active: false })
        {
            errors.Add($"Promo code {promo.Code} has expired.");
        }

        if (errors.Count > 0)
        {
            throw new InvalidOrderException(errors);
        }

        var quotedLines = lines.Select(line => PriceLine(menu, line)).ToList();
        var subtotal = quotedLines.Sum(line => line.LineTotal);

        // ADR-0005: the promo comes off the subtotal before tax. ADR-0004: tax on the discounted subtotal;
        // a percentage tip on the bill (discounted subtotal plus tax); the tip is not taxed.
        var (discount, appliedCode, notice) = promo is null ? (0m, null, null) : ApplyPromo(promo, subtotal);
        var taxable = subtotal - discount;
        var tax = Money.Round(taxable * menu.TaxRatePercent / 100m);
        var bill = taxable + tax;
        var tipAmount = tip.Kind switch
        {
            TipKind.Dollars => Money.Round(tip.Amount),
            TipKind.Percent => Money.Round(bill * tip.Amount / 100m),
            _ => 0m,
        };

        return new OrderQuote(quotedLines, subtotal, discount, tax, tipAmount, bill + tipAmount, appliedCode, notice);
    }

    // Codes ignore case and surrounding spaces (ADR-0005). An empty code means no promo.
    private static string? NormalizePromo(string? promoCode) =>
        string.IsNullOrWhiteSpace(promoCode) ? null : promoCode.Trim().ToUpperInvariant();

    private static (decimal Discount, string? AppliedCode, string? Notice) ApplyPromo(Promo promo, decimal subtotal) =>
        promo.Kind switch
        {
            PromoKind.PercentOff => (Money.Round(subtotal * promo.Value / 100m), promo.Code, null),

            PromoKind.AmountOffOverSubtotal when subtotal > promo.MinimumSubtotal!.Value =>
                (Math.Min(promo.Value, subtotal), promo.Code, null),

            PromoKind.AmountOffOverSubtotal =>
                (0m, null, $"{promo.Code} is not applied: the order must be over ${promo.MinimumSubtotal!.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)} before tax."),

            _ => throw new ArgumentOutOfRangeException(nameof(promo), promo.Kind, "Unknown promo kind."),
        };

    private static IEnumerable<string> ValidateTip(Tip tip)
    {
        if (tip.Kind == TipKind.None) yield break;

        if (tip.Amount < 0)
        {
            yield return "Tip cannot be negative.";
        }

        if (decimal.Round(tip.Amount, 2) != tip.Amount)
        {
            yield return "Tip must have at most 2 decimal places.";
        }

        if (tip.Kind == TipKind.Dollars && tip.Amount > OrderRules.MaxTipDollars)
        {
            yield return "Tip cannot be more than $500.00.";
        }

        if (tip.Kind == TipKind.Percent && tip.Amount > OrderRules.MaxTipPercent)
        {
            yield return "Tip percentage cannot be more than 100.";
        }
    }

    private static IEnumerable<string> ValidateLine(Menu menu, LineItem line)
    {
        if (line.Quantity < 1)
        {
            yield return "Quantity must be at least 1.";
        }

        if (menu.Sizes.All(s => s.Code != line.SizeCode))
        {
            yield return $"Unknown size '{line.SizeCode}'.";
        }

        var portions = 0;
        var seen = new HashSet<string>();
        foreach (var choice in line.Toppings)
        {
            var topping = menu.Toppings.FirstOrDefault(t => t.Code == choice.ToppingCode);
            if (topping is null)
            {
                yield return $"Unknown topping '{choice.ToppingCode}'.";
                continue;
            }

            if (!seen.Add(topping.Code))
            {
                yield return $"{topping.Name} is listed twice; ask for it as Double instead.";
            }

            if (choice.Double && !topping.AllowsDouble)
            {
                yield return $"{topping.Name} cannot be doubled.";
            }

            portions += choice.Double ? 2 : 1;
        }

        if (portions > OrderRules.MaxToppingPortionsPerPizza)
        {
            yield return $"A pizza can have at most {OrderRules.MaxToppingPortionsPerPizza} topping portions; this one has {portions}.";
        }
    }

    private static QuotedLine PriceLine(Menu menu, LineItem line)
    {
        var size = menu.Sizes.Single(s => s.Code == line.SizeCode);

        var perPizza = size.Price;
        foreach (var choice in line.Toppings)
        {
            var topping = menu.Toppings.Single(t => t.Code == choice.ToppingCode);
            var category = menu.ToppingCategories.Single(c => c.Code == topping.CategoryCode);
            var portions = choice.Double ? 2 : 1;
            perPizza += size.Price * category.PercentOfBasePrice / 100m * portions;
        }

        var lineTotal = Money.Round(line.Quantity * perPizza);
        return new QuotedLine(Describe(menu, size, line), lineTotal);
    }

    private static string Describe(Menu menu, Size size, LineItem line)
    {
        var toppings = line.Toppings.Count == 0
            ? "plain"
            : string.Join(", ", line.Toppings.Select(choice =>
            {
                var topping = menu.Toppings.Single(t => t.Code == choice.ToppingCode);
                return choice.Double ? $"Double {topping.Name}" : topping.Name;
            }));

        return $"{line.Quantity} x {size.Name} pizza: {toppings}";
    }
}
