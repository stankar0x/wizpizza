# ADR-0003: Money and rounding

- Status: Accepted
- Date: 2026-12-29

## Context
Some amounts are fractions of a cent: 10% promo, 6.5% tax, percentage tips, and future prices. Receipt lines must add up to the total.

## Decision
- Money is `decimal` in US dollars, never `double`.
- Each amount the customer sees (line total, discount, tax, tip) is rounded to cents once, half-up (0.005 rounds up).
- The total is the sum of those rounded amounts, so the receipt always adds up.
- Intermediate values (for example the subtotal before rounding) are not shown and are not rounded early.

## Consequences
- The total may differ by a cent from a single rounding of the unrounded figure; this is accepted because the receipt is the source of truth.
- Rounding lives in one `Money` helper in `Domain`, tested with half-cent cases.
