using System.Text.Json;
using WizPizza.Application;
using WizPizza.Domain;

namespace WizPizza.Infrastructure;

// Reads and validates the seed file. Nothing is written unless the whole file is valid (ADR-0007).
public static class MenuSeedParser
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static MenuSeed Parse(string json)
    {
        SeedFile? file;
        try
        {
            file = JsonSerializer.Deserialize<SeedFile>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new MenuSeedException($"Menu seed is not valid JSON: {ex.Message}");
        }

        if (file is null) throw new MenuSeedException("Menu seed is empty.");
        if (file.Version < 1) throw new MenuSeedException($"Menu seed version must be 1 or more, found {file.Version}.");
        if (file.TaxRatePercent is null) throw new MenuSeedException("Menu seed must have a taxRatePercent.");
        if (file.TaxRatePercent < 0 || file.TaxRatePercent >= 100)
        {
            throw new MenuSeedException($"taxRatePercent must be from 0 up to 100, found {file.TaxRatePercent}.");
        }

        var sizes = (file.Sizes ?? []).Select(s => new Size(s.Code, s.Name, s.Price)).ToList();
        var categories = (file.ToppingCategories ?? []).Select(c => new ToppingCategory(c.Code, c.Name, c.PercentOfBasePrice)).ToList();
        var toppings = (file.Toppings ?? []).Select(t => new Topping(t.Code, t.Name, t.Category, t.AllowsDouble)).ToList();
        var promos = (file.PromoCodes ?? []).Select(ParsePromo).ToList();

        EnsureUnique("size", sizes.Select(s => s.Code));
        EnsureUnique("topping category", categories.Select(c => c.Code));
        EnsureUnique("topping", toppings.Select(t => t.Code));
        EnsureUnique("promo", promos.Select(p => p.Code));

        foreach (var size in sizes)
        {
            if (size.Price <= 0) throw new MenuSeedException($"Size '{size.Code}' must have a price above zero.");
        }

        var categoryCodes = categories.Select(c => c.Code).ToHashSet();
        foreach (var topping in toppings)
        {
            if (!categoryCodes.Contains(topping.CategoryCode))
            {
                throw new MenuSeedException($"Topping '{topping.Code}' has unknown category '{topping.CategoryCode}'.");
            }
        }

        return new MenuSeed(file.Version, file.TaxRatePercent.Value, sizes, categories, toppings, promos);
    }

    // Promo codes are stored upper-case and compared ignoring case (ADR-0005). Each kind has its own required fields.
    private static Promo ParsePromo(PromoSeed seed)
    {
        var code = seed.Code.Trim().ToUpperInvariant();
        var kind = seed.Kind switch
        {
            "percentOff" => PromoKind.PercentOff,
            "amountOffOverSubtotal" => PromoKind.AmountOffOverSubtotal,
            _ => throw new MenuSeedException($"Promo '{code}' has unknown promo kind '{seed.Kind}'."),
        };

        if (kind == PromoKind.PercentOff)
        {
            if (seed.Value <= 0 || seed.Value > 100)
            {
                throw new MenuSeedException($"Promo '{code}' percentage must be above 0 and at most 100.");
            }

            return new Promo(code, kind, seed.Value, null, seed.Enabled ?? true);
        }

        if (seed.MinimumSubtotal is null)
        {
            throw new MenuSeedException($"Promo '{code}' needs a minimumSubtotal.");
        }

        if (seed.Value <= 0)
        {
            throw new MenuSeedException($"Promo '{code}' amount must be above zero.");
        }

        return new Promo(code, kind, seed.Value, seed.MinimumSubtotal, seed.Enabled ?? true);
    }

    private static void EnsureUnique(string kind, IEnumerable<string> codes)
    {
        var seen = new HashSet<string>();
        foreach (var code in codes)
        {
            if (!seen.Add(code)) throw new MenuSeedException($"Duplicate {kind} code '{code}'.");
        }
    }

    private sealed record SeedFile(
        int Version,
        decimal? TaxRatePercent,
        List<SizeSeed>? Sizes,
        List<CategorySeed>? ToppingCategories,
        List<ToppingSeed>? Toppings,
        List<PromoSeed>? PromoCodes);

    private sealed record SizeSeed(string Code, string Name, decimal Price);

    private sealed record CategorySeed(string Code, string Name, decimal PercentOfBasePrice);

    private sealed record ToppingSeed(string Code, string Name, string Category, bool AllowsDouble);

    // Enabled is optional; when absent the code is enabled (ADR-0013).
    private sealed record PromoSeed(string Code, string Kind, decimal Value, decimal? MinimumSubtotal, bool? Enabled = null);
}
