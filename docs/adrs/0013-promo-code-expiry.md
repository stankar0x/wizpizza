# ADR-0013: Promo code enable and disable (expiry)

- Status: Accepted
- Date: 2026-12-29

## Context
Promo codes are seed data (ADR-0005, ADR-0007). New codes arrive by adding them to the seed file, but there is no way to retire an old code: a code that should no longer work stays valid until the seed is edited and the menu reseeded. The owner wants to disable (expire) previous codes without deleting them, and to be able to turn them back on.

The seed is versioned and is applied only when its version is higher than the stored one (ADR-0007). Any state kept with the code must survive a seed upgrade, and an existing Docker volume must work without a manual migration.

## Decision
- Each promo has an active flag. A code is active unless it has been disabled. The default is active, so every existing code stays active after the upgrade.
- The flag is stored in its own table, `promo_states (code, active)`, not in `promo_codes`. Only codes that have been disabled or re-enabled have a row. The seed writes this table only when it applies a higher version, and then only for the flag it carries (see the amendment below). The `promo_codes` table is unchanged, so no `ALTER TABLE` migration is needed for existing volumes.
- The pricer refuses an inactive code the same way it refuses an unknown one: the order is rejected with `Promo code {CODE} has expired.`. The code is not applied and no discount is given. Quote, submit and update all share this check.
- An order that already holds a code which is then disabled is refused on its next quote, update or submit, with the same message. The customer removes the code to continue. Orders already placed keep the price they were given at submit (ADR-0008); disabling a code does not change them.
- Endpoints:
  - `GET /promos` lists every promo code with its `active` flag.
  - `PUT /promos/{code}` with body `{ "active": true | false }` sets the flag and returns the code and its flag. An unknown code returns 404 with an error message.
- The CLI gets `promos`, `promo enable CODE` and `promo disable CODE`. The web UI (ADR-0012) may add the same controls later; that is not part of this decision.
- Enabling and disabling are not authenticated. This matches the rest of the service: there is no admin login in the exercise scope (ADR-0007, phase 2).

## Consequences
- A promo has three states in practice: active, expired (disabled), and unknown. Only the first two are stored; unknown codes are rejected as before.
- Changing a code's flag changes the price of any order that is quoted or updated afterwards. It does not change placed orders.
- The `promo_codes` table keeps meaning "what codes exist and what they do". Operational state lives separately, so an ordinary restart or a repeated seed cannot undo a manual disable. Only a seed version that is applied for the first time overrides it (see the amendment).
- Stacking or scheduled expiry (an expiry date) is not included. An expiry date would be a new column in `promo_states` and a comparison with the clock; it can be added later without changing this decision.

## Amendment (seed enabled flag): how the seed sets a code's state
The first decision left the seed out of the state entirely, which made it hard to test an expired code: editing the seed did nothing. The owner asked for a simple flag in the seed, so the seed can enable or disable a code and add new ones for testing. This amendment replaces the rule that the seed never writes the state.

- Each promo in `seed/menu.json` may carry `"enabled": true` or `"enabled": false`. When absent, it is `true`, so existing seed entries keep working.
- When the seed is applied (a higher version only, as ADR-0007 says), it writes each promo's `enabled` value to `promo_states`, overwriting any earlier API change to that code. The seed is the source of truth at the moment it is applied.
- Between seed versions, `PUT /promos/{code}` (and the CLI) changes the state and it persists across restarts. A later seed version with a different value overrides it.
- Editing `enabled` in the file has no effect until `version` is raised. This is the same rule as for every other menu change, and it keeps a restart from undoing a manual change.
- Codes removed from the seed keep their stored state, which is harmless because they are no longer in the menu.
- The domain keeps the name `Active`. The seed keeps the simpler name `enabled`, which is the only name the owner sees.
