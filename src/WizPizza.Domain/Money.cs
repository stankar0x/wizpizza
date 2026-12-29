namespace WizPizza.Domain;

// Money rules (ADR-0003). All amounts are decimal dollars, rounded to cents once, half-up.
public static class Money
{
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
