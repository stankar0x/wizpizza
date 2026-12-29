using WizPizza.Application;

namespace WizPizza.Infrastructure;

// Applies a menu seed when its version is newer than the one stored (ADR-0007).
// An equal or older version leaves the database alone, so portal edits are not overwritten.
public sealed class MenuSeedImporter(IMenuRepository repository)
{
    public async Task ImportAsync(string json, CancellationToken cancellationToken = default)
    {
        var seed = MenuSeedParser.Parse(json);

        var stored = await repository.GetSeedVersionAsync(cancellationToken);
        if (stored is not null && seed.Version <= stored.Value)
        {
            return;
        }

        await repository.ApplySeedAsync(seed, cancellationToken);
    }
}
