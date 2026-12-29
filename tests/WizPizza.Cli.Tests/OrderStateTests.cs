using WizPizza.Cli;
using WizPizza.Contracts;

namespace WizPizza.Cli.Tests;

// Slice 8: the CLI keeps its order in a local file, so a restart can pick up an order that was not confirmed as sent.
public class OrderStateTests
{
    [Fact]
    public async Task Each_change_is_saved_so_an_unsent_order_survives_a_restart()
    {
        var store = new MemoryOrderStateStore();

        await RunAsync(new OrderBuilderTests.FakeOrderService(), store, "add 1 small\nquit\n");

        Assert.Single(store.Current!.Lines);
        Assert.Null(store.Current.PendingKey);
    }

    [Fact]
    public async Task A_sent_order_clears_the_saved_state()
    {
        var store = new MemoryOrderStateStore();

        await RunAsync(new OrderBuilderTests.FakeOrderService(), store, "add 1 small\nsend\nquit\n");

        Assert.Null(store.Current);
    }

    [Fact]
    public async Task An_order_in_progress_is_restored_on_start_without_a_prompt()
    {
        var store = new MemoryOrderStateStore
        {
            Current = new OrderState([new LineItemDto("small", 1, null)], new TipDto("none", 0m), null, 1.00m, null),
        };
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await RunAsync(service, store, "show\nquit\n");

        Assert.Contains("1 x Small pizza", output);
        Assert.DoesNotContain("Send it now?", output);
        Assert.Empty(service.OrderPosts);
    }

    [Fact]
    public async Task An_unconfirmed_send_is_offered_on_start_and_sent_with_the_same_key_when_confirmed()
    {
        var store = new MemoryOrderStateStore
        {
            Current = new OrderState([new LineItemDto("small", 1, null)], new TipDto("none", 0m), null, 1.00m, "key-1"),
        };
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await RunAsync(service, store, "yes\nquit\n");

        var post = Assert.Single(service.OrderPosts);
        Assert.Equal("key-1", post.Key);
        Assert.Contains("Send it now?", output);
        Assert.Contains("Order sent. Your order number is ", output);
        Assert.Null(store.Current);
    }

    [Fact]
    public async Task A_declined_resend_sends_nothing_and_keeps_the_order()
    {
        var store = new MemoryOrderStateStore
        {
            Current = new OrderState([new LineItemDto("small", 1, null)], new TipDto("none", 0m), null, 1.00m, "key-1"),
        };
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await RunAsync(service, store, "no\nquit\n");

        Assert.Empty(service.OrderPosts);
        Assert.Equal("key-1", store.Current!.PendingKey);
        Assert.Contains("Not sent.", output);
    }

    [Fact]
    public async Task A_price_that_moved_is_shown_before_the_resend_is_confirmed()
    {
        var store = new MemoryOrderStateStore
        {
            // Two lines, because the fake service prices each line at $1.00 whatever its quantity.
            Current = new OrderState([new LineItemDto("small", 1, null), new LineItemDto("large", 1, null)], new TipDto("none", 0m), null, 1.00m, "key-1"),
        };
        var service = new OrderBuilderTests.FakeOrderService();

        var output = await RunAsync(service, store, "yes\nquit\n");

        Assert.Contains("The price has changed since you started this order.", output);
        var post = Assert.Single(service.OrderPosts);
        Assert.Contains("\"expectedTotal\":2.00", post.Body);
        Assert.Equal("key-1", post.Key);
    }

    [Fact]
    public async Task An_unreachable_service_on_start_keeps_the_unconfirmed_send()
    {
        var store = new MemoryOrderStateStore
        {
            Current = new OrderState([new LineItemDto("small", 1, null)], new TipDto("none", 0m), null, 1.00m, "key-1"),
        };
        var service = new OrderBuilderTests.FakeOrderService { FailAfterQuotes = 0 };

        var output = await RunAsync(service, store, "quit\n");

        Assert.Contains("Cannot reach the order service", output);
        Assert.Empty(service.OrderPosts);
        Assert.Equal("key-1", store.Current!.PendingKey);
    }

    [Fact]
    public void The_file_store_keeps_the_state_until_it_is_cleared()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wizpizza-state-{Guid.NewGuid():N}.json");
        try
        {
            var store = new FileOrderStateStore(path);
            Assert.Null(store.Load());

            store.Save(new OrderState([new LineItemDto("large", 2, null)], new TipDto("percent", 15m), "SAVE5", 30.00m, "key-9"));
            var loaded = new FileOrderStateStore(path).Load();

            Assert.NotNull(loaded);
            Assert.Equal("large", loaded.Lines.Single().Size);
            Assert.Equal("percent", loaded.Tip.Type);
            Assert.Equal("SAVE5", loaded.Promo);
            Assert.Equal(30.00m, loaded.LastTotal);
            Assert.Equal("key-9", loaded.PendingKey);

            store.Clear();
            Assert.Null(new FileOrderStateStore(path).Load());
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static async Task<string> RunAsync(OrderBuilderTests.FakeOrderService service, IOrderStateStore store, string script)
    {
        var http = new HttpClient(service) { BaseAddress = new Uri("http://localhost:8080") };
        var output = new StringWriter();
        var app = new CliApp(new WizPizza.ApiClient.OrderServiceClient(http), new StringReader(script), output, store);
        await app.RunAsync();
        return output.ToString();
    }

    private sealed class MemoryOrderStateStore : IOrderStateStore
    {
        public OrderState? Current { get; set; }

        public OrderState? Load() => Current;

        public void Save(OrderState state) => Current = state;

        public void Clear() => Current = null;
    }
}
