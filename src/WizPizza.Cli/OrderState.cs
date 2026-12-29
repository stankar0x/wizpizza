using System.Text.Json;
using WizPizza.Contracts;

namespace WizPizza.Cli;

// The order the builder holds, kept on this machine so a restart can pick it up (slice 8).
// PendingKey is set while a send is unconfirmed: the same key is used again, so the order cannot be placed twice (ADR-0008).
public sealed record OrderState(
    IReadOnlyList<LineItemDto> Lines,
    TipDto Tip,
    string? Promo,
    decimal? LastTotal,
    string? PendingKey);

public interface IOrderStateStore
{
    OrderState? Load();

    void Save(OrderState state);

    void Clear();
}

// Used when no file is configured, for example in tests that do not look at saved state.
public sealed class NullOrderStateStore : IOrderStateStore
{
    public OrderState? Load() => null;

    public void Save(OrderState state) { }

    public void Clear() { }
}

// Keeps the state in one JSON file. A missing or unreadable file means there is nothing to resume.
public sealed class FileOrderStateStore(string path) : IOrderStateStore
{
    public OrderState? Load()
    {
        if (!File.Exists(path)) return null;

        try
        {
            return JsonSerializer.Deserialize<OrderState>(File.ReadAllText(path), JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Save(OrderState state)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (directory is not null) Directory.CreateDirectory(directory);
        File.WriteAllText(path, JsonSerializer.Serialize(state, JsonSerializerOptions.Web));
    }

    public void Clear()
    {
        if (File.Exists(path)) File.Delete(path);
    }
}
