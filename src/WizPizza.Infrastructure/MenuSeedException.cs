namespace WizPizza.Infrastructure;

// Raised when a menu seed file is invalid. The message says what to fix.
public sealed class MenuSeedException(string message) : Exception(message);
