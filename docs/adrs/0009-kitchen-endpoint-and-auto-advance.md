# ADR-0009: Kitchen endpoint and optional auto-advance timer

- Status: Accepted
- Date: 2026-12-29

## Context
The restaurant side must move orders through their statuses. There is no real kitchen integration. The demo needs both precise control and hands-off progress.

## Decision
- `POST /kitchen/orders/{id}/advance` moves one order one step forward. It is the only way statuses change.
- An optional auto-advance timer is off by default. It is enabled by the start flag `--auto-advance <duration>` (for example `30s`). When enabled, it calls the kitchen endpoint internally on that interval for each order that is not yet Delivered.
- Enable it with: `docker compose run --service-ports api --auto-advance 30s`.
- Advancing a cancelled order is refused.

## Built (task 6)
- `POST /kitchen/orders/{id}/advance` is built, with the forward-only rules in `OrderLifecycle` (Domain). The timer is task 7 and is not built yet.

## Consequences
- Tests can drive the lifecycle deterministically through the endpoint.
- The timer is a demo feature; it is not part of the business rules and can be removed without affecting them.
