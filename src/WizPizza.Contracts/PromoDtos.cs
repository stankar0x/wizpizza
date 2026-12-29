namespace WizPizza.Contracts;

// One promo code and whether it is active (ADR-0013). An inactive code is expired: quotes refuse it.
public sealed record PromoStatusDto(string Code, bool Active);

// Body of PUT /promos/{code}. Active is true to enable a code, false to expire it.
public sealed record SetPromoRequest(bool Active);
