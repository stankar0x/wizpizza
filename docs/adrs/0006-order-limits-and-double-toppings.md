# ADR-0006: Order limits and double toppings

- Status: Accepted
- Date: 2026-12-29

## Context
The order must stay within what a kitchen can make, and customers ask for doubles ("double pepperoni"). The brief lists 11 toppings; mushrooms are added by us.

## Decision
- 1 to 50 pizzas per order, counted across all lines.
- 0 to 20 topping portions per pizza. A double counts as 2 portions.
- A double is a single topping on the line (shown as "Double pepperoni"), priced at twice the topping price. It is not listed as a second item.
- Doubles are allowed per topping, by a data setting. Initially allowed for: pepperoni, sausage, bacon, chicken, extra cheese, mushrooms.
- Mushrooms are a basic topping (8% of base price). This goes beyond the brief and is noted in the README.
- Tip: zero or more, at most 2 decimals, at most 100% of the bill or $500.
- An order must contain at least one line before it can be submitted.
- Each topping appears at most once per pizza unless it allows doubles.

## Consequences
- Limits are constants in the menu/policy data where they vary by item, and in `Domain` where they are fixed rules (50 pizzas, 20 portions).
- Validation returns a specific message for each refusal.
