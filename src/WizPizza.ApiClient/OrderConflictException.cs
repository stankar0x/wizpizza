using WizPizza.Contracts;

namespace WizPizza.ApiClient;

// The service refused to place the order because it conflicts with the earlier state. Quote is set when the price changed,
// so the caller can show the new total and ask the customer to confirm it.
public sealed class OrderConflictException(IReadOnlyList<string> errors, QuoteResponse? quote)
    : Exception(string.Join(" ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;

    public QuoteResponse? Quote { get; } = quote;
}
