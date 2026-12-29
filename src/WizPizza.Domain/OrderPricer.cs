namespace WizPizza.Domain;

// Prices an order from the menu and enforces the order rules. Pure: no storage, no HTTP (ADR-0002).
public static class OrderPricer
{
    public static OrderQuote Quote(Menu menu, IReadOnlyList<LineItem> lines)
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

        if (errors.Count > 0)
        {
            throw new InvalidOrderException(errors);
        }

        var quotedLines = lines.Select(line => PriceLine(menu, line)).ToList();
        var subtotal = quotedLines.Sum(line => line.LineTotal);
        return new OrderQuote(quotedLines, subtotal);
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
