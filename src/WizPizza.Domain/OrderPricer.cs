namespace WizPizza.Domain;

// Prices an order from the menu and enforces the order rules. Pure: no storage, no HTTP (ADR-0002).
public static class OrderPricer
{
    public static OrderQuote Quote(Menu menu, IReadOnlyList<LineItem> lines) => Quote(menu, lines, Tip.None);

    public static OrderQuote Quote(Menu menu, IReadOnlyList<LineItem> lines, Tip tip)
    {
        var errors = new List<string>();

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

        if (errors.Count > 0)
        {
            throw new InvalidOrderException(errors);
        }

        var quotedLines = lines.Select(line => PriceLine(menu, line)).ToList();
        var subtotal = quotedLines.Sum(line => line.LineTotal);

        // ADR-0004: tax on the subtotal; a percentage tip on the bill (subtotal plus tax); the tip is not taxed.
        var tax = Money.Round(subtotal * menu.TaxRatePercent / 100m);
        var bill = subtotal + tax;
        var tipAmount = tip.Kind switch
        {
            TipKind.Dollars => Money.Round(tip.Amount),
            TipKind.Percent => Money.Round(bill * tip.Amount / 100m),
            _ => 0m,
        };

        return new OrderQuote(quotedLines, subtotal, tax, tipAmount, bill + tipAmount);
    }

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
