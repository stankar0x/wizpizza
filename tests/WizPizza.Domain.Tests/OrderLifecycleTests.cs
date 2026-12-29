using WizPizza.Domain;

namespace WizPizza.Domain.Tests;

// Slice 6: an order moves forward one step at a time (ADR-0009), and only an order that has not started can change or be cancelled (ADR-0008).
public class OrderLifecycleTests
{
    [Theory]
    [InlineData(OrderStatus.NotStarted, OrderStatus.Started)]
    [InlineData(OrderStatus.Started, OrderStatus.ReadyForPickup)]
    [InlineData(OrderStatus.ReadyForPickup, OrderStatus.Delivered)]
    public void Advancing_moves_the_order_one_step_forward(OrderStatus from, OrderStatus to)
    {
        Assert.True(OrderLifecycle.CanAdvance(from));
        Assert.Equal(to, OrderLifecycle.Advance(from));
    }

    [Theory]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void A_delivered_or_cancelled_order_cannot_advance(OrderStatus status)
    {
        Assert.False(OrderLifecycle.CanAdvance(status));
        Assert.Throws<InvalidOperationException>(() => OrderLifecycle.Advance(status));
    }

    [Theory]
    [InlineData(OrderStatus.NotStarted, true)]
    [InlineData(OrderStatus.Started, false)]
    [InlineData(OrderStatus.ReadyForPickup, false)]
    [InlineData(OrderStatus.Delivered, false)]
    [InlineData(OrderStatus.Cancelled, false)]
    public void Only_an_order_that_has_not_started_can_be_changed_or_cancelled(OrderStatus status, bool expected) =>
        Assert.Equal(expected, OrderLifecycle.CanBeChanged(status));
}
