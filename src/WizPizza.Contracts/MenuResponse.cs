namespace WizPizza.Contracts;

// Wire format for GET /menu. Shared by the API and every client.
public sealed record MenuResponse(
    IReadOnlyList<SizeDto> Sizes,
    IReadOnlyList<ToppingCategoryDto> ToppingCategories,
    IReadOnlyList<ToppingDto> Toppings);

public sealed record SizeDto(string Code, string Name, decimal Price);

public sealed record ToppingCategoryDto(string Code, string Name, decimal PercentOfBasePrice);

public sealed record ToppingDto(string Code, string Name, string Category, bool AllowsDouble);
