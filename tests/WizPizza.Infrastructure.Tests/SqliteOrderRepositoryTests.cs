using WizPizza.Domain;
using WizPizza.Infrastructure;

namespace WizPizza.Infrastructure.Tests;

// ADR-0008: one order per idempotency key, even when requests race; orders survive a restart.
public class SqliteOrderRepositoryTests
{
    [Fact]
    public async Task An_order_is_found_by_its_idempotency_key()
    {
        await using var repository = await SqliteOrderRepository.OpenAsync("Data Source=:memory:");

        await repository.AddIfNewKeyAsync(OrderWith("ord-1", "key-1"));

        var found = await repository.FindByIdempotencyKeyAsync("key-1");
        Assert.NotNull(found);
        Assert.Equal("ord-1", found.Id);
        Assert.Equal(OrderStatus.NotStarted, found.Status);
        Assert.Equal(5.33m, found.Quote.Total);
    }

    [Fact]
    public async Task A_second_order_with_the_same_key_is_not_stored()
    {
        await using var repository = await SqliteOrderRepository.OpenAsync("Data Source=:memory:");
        await repository.AddIfNewKeyAsync(OrderWith("ord-1", "key-1"));

        var stored = await repository.AddIfNewKeyAsync(OrderWith("ord-2", "key-1"));

        Assert.False(stored);
        var found = await repository.FindByIdempotencyKeyAsync("key-1");
        Assert.Equal("ord-1", found!.Id);
    }

    [Fact]
    public async Task Concurrent_submissions_with_one_key_store_exactly_one_order()
    {
        await using var repository = await SqliteOrderRepository.OpenAsync("Data Source=:memory:");

        var results = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(i => repository.AddIfNewKeyAsync(OrderWith($"ord-{i}", "shared-key"))));

        Assert.Equal(1, results.Count(stored => stored));
    }

    [Fact]
    public async Task Orders_survive_closing_and_reopening_the_database()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wizpizza-orders-{Guid.NewGuid():N}.db");
        try
        {
            await using (var first = await SqliteOrderRepository.OpenAsync($"Data Source={path}"))
            {
                await first.AddIfNewKeyAsync(OrderWith("ord-1", "key-1"));
            }

            await using var reopened = await SqliteOrderRepository.OpenAsync($"Data Source={path}");
            var found = await reopened.FindByIdempotencyKeyAsync("key-1");

            Assert.NotNull(found);
            Assert.Equal("ord-1", found.Id);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public async Task An_order_is_found_by_its_id_and_missing_ids_are_not_found()
    {
        await using var repository = await SqliteOrderRepository.OpenAsync("Data Source=:memory:");
        await repository.AddIfNewKeyAsync(OrderWith("ord-1", "key-1"));

        Assert.Equal("ord-1", (await repository.FindAsync("ord-1"))!.Id);
        Assert.Null(await repository.FindAsync("ord-missing"));
    }

    // Slice 6: a change is written only if the version it was based on is still the stored one (ADR-0008).
    [Fact]
    public async Task A_replacement_is_written_only_when_the_version_it_is_based_on_is_current()
    {
        await using var repository = await SqliteOrderRepository.OpenAsync("Data Source=:memory:");
        await repository.AddIfNewKeyAsync(OrderWith("ord-1", "key-1"));
        var started = OrderWith("ord-1", "key-1") with { Status = OrderStatus.Started, Version = 2 };

        Assert.True(await repository.TryReplaceAsync(started, expectedVersion: 1));
        Assert.False(await repository.TryReplaceAsync(started with { Version = 3 }, expectedVersion: 1));

        var found = await repository.FindAsync("ord-1");
        Assert.Equal(OrderStatus.Started, found!.Status);
        Assert.Equal(2, found.Version);
    }

    // Slice 7: the timer advances open orders only; delivered and cancelled orders are left alone.
    [Fact]
    public async Task Open_orders_are_listed_and_delivered_or_cancelled_ones_are_not()
    {
        await using var repository = await SqliteOrderRepository.OpenAsync("Data Source=:memory:");
        await repository.AddIfNewKeyAsync(OrderWith("open", "key-open"));
        await repository.AddIfNewKeyAsync(OrderWith("done", "key-done"));
        await repository.TryReplaceAsync(OrderWith("done", "key-done") with { Status = OrderStatus.Delivered, Version = 2 }, 1);
        await repository.AddIfNewKeyAsync(OrderWith("cancelled", "key-cancelled"));
        await repository.TryReplaceAsync(OrderWith("cancelled", "key-cancelled") with { Status = OrderStatus.Cancelled, Version = 2 }, 1);

        var open = await repository.FindOpenAsync();

        Assert.Equal(["open"], open.Select(order => order.Id));
    }

    private static PlacedOrder OrderWith(string id, string key) => new(
        Id: id,
        IdempotencyKey: key,
        Fingerprint: "fingerprint",
        Lines: [new LineItem("small", 1, [])],
        Tip: Tip.None,
        PromoCode: null,
        Quote: new OrderQuote(
            [new QuotedLine("1 x Small pizza: plain", 5.00m)],
            Subtotal: 5.00m,
            Discount: 0m,
            Tax: 0.33m,
            TipAmount: 0m,
            Total: 5.33m,
            PromoCode: null,
            PromoNotice: null),
        Status: OrderStatus.NotStarted,
        Version: 1);
}
