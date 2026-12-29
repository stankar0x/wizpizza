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
