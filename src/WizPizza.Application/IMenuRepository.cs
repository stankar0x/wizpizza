using WizPizza.Domain;

namespace WizPizza.Application;

// Storage for the menu. Pricing and the API read the menu through this interface (ADR-0007),
// so the storage technology can change without touching the rules.
public interface IMenuRepository
{
    Task<Menu> GetMenuAsync(CancellationToken cancellationToken = default);

    // The seed version last applied, or null if no seed has been applied yet.
    Task<int?> GetSeedVersionAsync(CancellationToken cancellationToken = default);

    // ADR-0013: enables or disables a promo code. Returns false when no promo has that code.
    Task<bool> SetPromoActiveAsync(string code, bool active, CancellationToken cancellationToken = default);

    // Writes the whole seed in one transaction: adds and updates entries and records its version.
    Task ApplySeedAsync(MenuSeed seed, CancellationToken cancellationToken = default);
}
