# ADR-0005: Promo code policy

- Status: Accepted
- Date: 2026-12-29

## Context
Two codes exist: ILOVEPIZZA (10% off the total before tax) and SAVE5 ($5 off when the pre-tax total is over $20). They cannot be combined. A future code may have its own conditions and conflicts.

## Decision
- An order holds at most one promo code. Entering a second is refused with a message; the first stays.
- Codes are matched ignoring case and surrounding spaces.
- SAVE5 requires the pre-discount subtotal to be strictly greater than $20.00. $20.00 does not qualify.
- If an applied SAVE5 no longer qualifies (items removed), it stays on the order with no discount and a clear message; it applies again automatically once the order qualifies.
- Each promo is a class implementing `IPromoPolicy` (condition, discount, conflicts). The pricing engine only calls the interface. Promo definitions are data (code, type, parameters) in the menu database (ADR-0007).
- The API returns a list of applied promos, so stacking later is a policy change, not a contract change.

## Consequences
- A new code with new conditions needs one new policy class only if its kind of rule is new; a new code of an existing kind is data.
- The "one promo" rule is enforced in the policy set, so it can be relaxed later.

## Amendment (task 4): how it was built
The design changed when it was implemented, to keep it simple for the 3-hour exercise:
- Promo kinds are a `PromoKind` enum (`percentOff`, `amountOffOverSubtotal`) with one `switch` in `OrderPricer`, not an `IPromoPolicy` class per promo. A new code of an existing kind is seed data. A new kind is a new enum case and a new branch.
- The request carries one `promoCode`, not a list, so an order holds at most one promo by the shape of the contract. The API returns one `promoCode` and any `promoNotice`. Stacking later means changing the contract, not just the rules.
- Promo codes are stored upper-case in `promo_codes`, and the seed file version moves to 3 to add them.
- "Conflicts" between codes are covered by the one-promo rule and are not modelled separately.
