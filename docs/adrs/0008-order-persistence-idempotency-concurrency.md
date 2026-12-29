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

## Built (task 5)
- Table `orders`: `id` (primary key, a Guid in "N" form), `idempotency_key` (unique), `fingerprint`, `status`, `version`, and the order body as JSON.
- The fingerprint is a SHA-256 of the canonical JSON of the lines, tip and promo code (not the expected total).
- `POST /orders` order of checks: missing key → 400; key already stored → same fingerprint returns 200 with the original order, different fingerprint returns 409; otherwise the order is priced, and an expected total that does not match returns 409 with the new quote. A new order returns 201.
- `AddIfNewKeyAsync` uses `INSERT ... ON CONFLICT(idempotency_key) DO NOTHING`. If the insert affects no row, a concurrent request with the same key won, and the replay path reads the stored order.
- The repository serialises access through a gate, so the replay read and the insert do not interleave.

## Built (task 6)
- `PUT /orders/{id}` carries the `version` the customer last saw and the total they confirmed. A stale version is refused with 409; a moved price with 409 and the new quote. The whole order is re-priced.
- Cancel and kitchen advance take no version. They read the order, decide the change, and write it with one conditional `UPDATE ... WHERE id = @id AND version = @expected`. Every status change also moves `version`, so the version check also covers the status. A lost race reads the order again and decides again: a cancel that loses to a kitchen start is refused with 409 and the state the order is now in.
- Repeating a cancel of a cancelled order succeeds and writes nothing.
- Changing an order keeps its idempotency key and fingerprint, so a retry of the original submit returns the order as it is now, not as first submitted.
- Only `NotStarted` can be changed or cancelled; `Cancelled` is reached only from `NotStarted`.

## Built (task 8)
- The CLI keeps its draft order in a local JSON file (`~/.wizpizza/order-state.json`, or `WIZPIZZA_STATE_PATH`), saved after each change and before each send. The pending key is in the file, so a restart can resend with the same key. Retry safety depends on the key surviving restarts.
- A sent order clears the file. A placed order is not a draft and is never saved as one.
- On start, a draft is restored and re-quoted. An unconfirmed send is offered again; the customer confirms the total shown at that moment.
