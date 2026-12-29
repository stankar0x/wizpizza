# ADR-0004: Tax and tip bases

- Status: Accepted
- Date: 2026-12-29

## Context
The brief says tax is 6.5% of the total order and that a tip is either a dollar amount or a percentage of the "total bill". It does not say whether the bill includes tax, nor whether tax applies to the tip.

## Decision
- Order of calculation: subtotal of lines, minus discount, = taxable subtotal; tax = 6.5% of the taxable subtotal; bill = taxable subtotal + tax.
- Percentage tip = percentage of the bill (after discount, including tax).
- Tip is not taxed.
- Order total = bill + tip.

Worked example: $20.00 of pizza, ILOVEPIZZA (10%): taxable $18.00, tax $1.17, bill $19.17. A 15% tip is $2.88 (rounded from $2.8755), total $22.05.

## Consequences
- The tip is calculated from the bill, not the subtotal, which is the more literal reading of "total bill".
- Tax is never charged on tips.
