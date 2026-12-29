namespace WizPizza.ApiClient;

// The service refused the order. Errors are the customer-facing messages it sent back.
public sealed class OrderRejectedException(IReadOnlyList<string> errors)
    : Exception(string.Join(" ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
