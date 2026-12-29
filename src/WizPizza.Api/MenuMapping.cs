using WizPizza.Contracts;
using WizPizza.Domain;

namespace WizPizza.Api;

// Converts domain menu types to the wire format. Kept out of the domain so it does not depend on HTTP shapes.
public static class MenuMapping
{
    public static MenuResponse ToResponse(Menu menu) => new(
        menu.Sizes.Select(s => new SizeDto(s.Code, s.Name, s.Price)).ToList(),
        menu.ToppingCategories.Select(c => new ToppingCategoryDto(c.Code, c.Name, c.PercentOfBasePrice)).ToList(),
        menu.Toppings.Select(t => new ToppingDto(t.Code, t.Name, t.CategoryCode, t.AllowsDouble)).ToList());
}
