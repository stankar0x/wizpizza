# ADR-0007: Menu in SQLite with a versioned seed file

- Status: Accepted
- Date: 2026-12-29

## Context
Sizes, toppings, categories, tax rate and promos must be extensible without changing pricing code. A phase 2 admin portal will edit them later. Admin UI is out of scope now.

## Decision
- The menu lives in SQLite. The service reads it through an interface (`IMenuRepository`) on each request, so a change takes effect without restart.
- The menu is loaded from `seed/menu.json`, which has a `version` number. At startup, if the file's version is higher than the version stored in the database, its entries are applied once. Otherwise the database is left alone.
- To change an existing entry (for example allow double tomatoes), edit the file and raise its version.
- A new size, category, topping or promo code is data. A new kind of promo rule needs a new policy class (ADR-0005).
- Phase 2 may add admin endpoints. Existing pricing and order code does not change.

## Consequences
- Portal edits are not overwritten by the seed unless the file version is raised.
- The seed format must be validated at load; invalid files stop startup with a clear error.
