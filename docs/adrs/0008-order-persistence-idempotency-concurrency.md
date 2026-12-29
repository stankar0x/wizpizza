# ADR-0008: Order persistence, idempotency and concurrency

- Status: Accepted
- Date: 2026-12-29

## Context
Customers on unreliable connections retry after timeouts. A retry must not create a second order. A cancel and a kitchen start can happen at the same moment. Orders must survive a service restart.

## Decision
- Orders are stored in SQLite behind `IOrderRepository`, with a file on a named Docker volume.
- Submit requires an `Idempotency-Key` header chosen by the client. The key is unique in the database.
  - Same key and same contents: return the original order ID and status (no new order).
  - Same key and different contents: reject with 409 Conflict.
- An order records its price breakdown at submit. Updates re-price the whole order at current menu prices.
- Update and cancel are allowed only while status is Not Started. Each is a single conditional write: `UPDATE ... WHERE id = @id AND status = 'NotStarted' AND version = @version`. Zero rows updated means the order changed; the caller gets the current state and a message.
- Each successful change increments `version`. Repeating an identical successful cancel returns success.
- Status moves only forward: Not Started, Started, Ready for Pickup, Delivered. Cancelled is terminal and reachable only from Not Started.
- Cancel racing the kitchen start: exactly one write succeeds, because the database applies the conditional update atomically.

## Consequences
- Idempotency keys are stored with the order; they are not reused across orders.
- Retry safety depends on the client keeping the key until it receives an order ID.
- SQLite serialises writes; that is sufficient for one restaurant.
