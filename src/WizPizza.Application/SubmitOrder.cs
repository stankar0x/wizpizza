using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WizPizza.Domain;

namespace WizPizza.Application;

// The result of submitting an order. IsReplay is true when the key was already used for this same order.
public sealed record SubmitResult(PlacedOrder Order, bool IsReplay);

// Places an order once per idempotency key (ADR-0008). The key is checked before the price is worked out,
// so a retry after a timeout returns the original order and is never priced or stored a second time.
public sealed class SubmitOrder(IOrderRepository orders, QuoteOrder quoteOrder)
{
    public async Task<SubmitResult> ExecuteAsync(
        string idempotencyKey,
        IReadOnlyList<LineItem> lines,
        Tip tip,
        string? promoCode,
        decimal expectedTotal,
        CancellationToken cancellationToken = default)
    {
        var fingerprint = OrderFingerprint.Of(lines, tip, promoCode);

        var existing = await orders.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
        if (existing is not null)
        {
            return Replay(existing, fingerprint);
        }

        if (lines.Count == 0)
        {
            throw new InvalidOrderException(["An order needs at least one pizza before it can be sent."]);
        }

        var quote = await quoteOrder.ExecuteAsync(lines, tip, promoCode, cancellationToken);
        if (quote.Total != expectedTotal)
        {
            throw new PriceChangedException(quote);
        }

        var order = new PlacedOrder(
            Id: Guid.NewGuid().ToString("N"),
            IdempotencyKey: idempotencyKey,
            Fingerprint: fingerprint,
            Lines: lines,
            Tip: tip,
            PromoCode: promoCode is null ? null : promoCode.Trim().ToUpperInvariant(),
            Quote: quote,
            Status: OrderStatus.NotStarted,
            Version: 1);

        if (await orders.AddIfNewKeyAsync(order, cancellationToken))
        {
            return new SubmitResult(order, false);
        }

        // Another request with the same key was stored first. Treat this one as a retry of that order.
        var winner = await orders.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken)
            ?? throw new InvalidOperationException("An order with this idempotency key disappeared while it was being stored.");
        return Replay(winner, fingerprint);
    }

    private static SubmitResult Replay(PlacedOrder existing, string fingerprint) =>
        existing.Fingerprint == fingerprint
            ? new SubmitResult(existing, true)
            : throw new IdempotencyKeyConflictException();
}

// Identifies an order by its contents, so the same key with different contents is caught.
public static class OrderFingerprint
{
    public static string Of(IReadOnlyList<LineItem> lines, Tip tip, string? promoCode)
    {
        var canonical = JsonSerializer.Serialize(new
        {
            lines,
            tip = new { tip.Kind, tip.Amount },
            promo = promoCode is null ? null : promoCode.Trim().ToUpperInvariant(),
        });
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(hash);
    }
}
