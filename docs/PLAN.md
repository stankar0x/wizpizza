# WizPizza: agreed requirements and build plan

## Context
Take-home exercise "Pizza-Driven Development": a pizza order builder plus a separate order service.
The goal is to record the agreed decisions, then build test-first.
The brief allows 3 hours; we aim for about **2:30** and list what was cut.

## Where this plan and the documents go
This plan is part of the submission. The first task copies it to `docs/PLAN.md`.

| File | Content |
|---|---|
| `docs/PLAN.md` | This plan |
| `docs/adrs/README.md` | Index of all ADRs with status |
| `docs/adrs/NNNN-*.md` | One decision each (list below) |
| `README.md` | Run and test commands, API examples, assumptions, design write-up, invariants tested and not tested, cut list, AI usage note; links to the plan and ADRs |
| `AGENTS.md` | Rules for AI agents (outline below) |
| `CLAUDE.md` | One line, `@AGENTS.md`, so Claude Code loads the same rules |

## README subsection: "Run and test it manually"
Written for someone who has never seen the project. Every step gives the exact command or keys and the expected result.

1. **Prerequisites:** .NET 11 SDK, Docker with Compose, git; how to check each one.
2. **Start:** clone, `docker compose up --build`, check `GET /menu`, start the CLI in a second terminal.
3. **Walkthrough:** build an order, edit and remove lines and toppings, add a double, show the description.
4. **Pricing checks:** worked examples with expected totals, both tip modes, both promo codes, SAVE5 at and above $20, a second promo code.
5. **Invalid input:** each limit and the message it should produce.
6. **Lifecycle:** submit, query, update, cancel, advance with the kitchen endpoint, cancel after start is refused, auto-advance timer.
7. **Failure cases:** resend with the same idempotency key, stop the service mid-order, restart and confirm orders persist, close the CLI and resume.
8. **Reset and stop:** remove the database volume and shut down.
9. **Automated tests:** `dotnet test`.

The skeleton is written in task 0, each task adds its own steps, and task 9 runs the whole walkthrough from a fresh clone.

## ADRs
| # | Decision |
|---|---|
| 0001 | C# / .NET 11 and layered architecture |
| 0002 | Only the service calculates prices |
| 0003 | Money and rounding |
| 0004 | Tax and tip bases |
| 0005 | Promo code policy |
| 0006 | Order limits and double toppings |
| 0007 | Menu in SQLite with a versioned seed file |
| 0008 | Order persistence, idempotency and concurrency |
| 0009 | Kitchen endpoint and optional auto-advance timer |
| 0010 | Order service runs in Docker, CLI on the host |
| 0011 | TDD and git workflow |

## AGENTS.md outline
- Read `docs/PLAN.md` and `docs/adrs` first; a change of decision needs a new or updated ADR.
- SOLID in all code, including code written to reach green.
- TDD: write the failing test, stop for review; make it pass, stop again. Refactor only when approved, otherwise note it in `docs/tech-debt.md`.
- One branch per task. Agents never commit, merge or push.
- Dependencies point inward; `Domain` depends on nothing.
- Money is `decimal`; only the service prices orders; menu values come from data, not constants.
- Commands: `dotnet build`, `dotnet test`, `docker compose up --build`, `dotnet run --project src/WizPizza.Cli`.

## Decisions

### Architecture
- C# / .NET 11, ASP.NET Core minimal API, xUnit.
- Projects: `Domain` (pricing and order rules), `Application` (use cases, interfaces), `Infrastructure` (SQLite, seed), `Api`, `Contracts`, `ApiClient`, `Cli`. Dependencies point inward.
- Interactive CLI now; a web UI can be added later on the same API.

### Running
- The order service runs in Docker (Linux container, Docker Desktop): `Dockerfile` and `compose.yaml`, SQLite on a named volume.
- The CLI runs on the host with `dotnet run` and connects over HTTP.
- Tests run on the host with `dotnet test`.

### Pricing
- The client requests a quote after every change; if the service is unreachable it shows the last total marked out of date.
- Submit and update carry the total the customer saw; a mismatch is rejected with the new quote.
- `decimal` money. Each shown amount (line, discount, tax, tip) is rounded half-up once; the total is their sum.
- Tax applies to the subtotal after discount. Percentage tip is on that subtotal plus tax. Tip is not taxed.
- One promo code per order; a second is refused until the first is removed. The rule is a replaceable policy, and the contract carries a list so stacking later needs no contract change.
- SAVE5 needs a pre-discount subtotal strictly over $20. If it stops qualifying, the code stays with no discount and a clear message, and applies again when it qualifies.
- A placed order keeps its saved price breakdown. An update re-prices the whole order at current prices.

### Limits
- 1 to 50 pizzas per order.
- 0 to 20 toppings per pizza; a double counts as 2.
- A double is one line ("Double pepperoni") at twice the topping price.
- Double allowed (a per-topping setting): pepperoni, sausage, bacon, chicken, extra cheese, mushrooms.
- Mushrooms are added as a basic topping (beyond the brief).
- Tip: zero or more, at most 2 decimals, up to 100% or $500.
- Promo codes ignore case and surrounding spaces. An order needs at least one line to be submitted.

### Menu
- Stored in SQLite, read on each request through an interface.
- Loaded from a versioned JSON seed file: a higher version applies its changes once; otherwise the database is left alone.
- A new size, category, topping or promo setting is data. A new kind of promo rule is a new class.
- No admin features now. Phase 2 may add admin endpoints without changing existing pricing or order code.

### Order service and lifecycle
- SQLite behind a repository interface.
- Statuses: Not Started, Started, Ready for Pickup, Delivered, plus Cancelled.
- Submit uses a client idempotency key. Same key and contents returns the same ID; different contents is rejected. The key is checked before the price, and is unique in the database.
- Update and cancel succeed only while Not Started, as one atomic conditional write; the first write wins. Updates carry a version number. Repeating a successful cancel or an identical update succeeds.
- Kitchen endpoint advances one step, forward only.
- Optional timer, off by default, enabled by a start flag (`docker compose run --service-ports api --auto-advance 30s`); it calls the kitchen endpoint.
- CLI saves the key and order to a local file before sending and the order ID after; on restart it offers to resend.

### API
`GET /menu`, `POST /quotes`, `POST /orders` (`Idempotency-Key` header), `GET /orders/{id}`, `PUT /orders/{id}`, `POST /orders/{id}/cancel`, `POST /kitchen/orders/{id}/advance`.

## Ways of working
- Test first: the tests are written and run to fail before the code. No review pause between red and green (amended in ADR-0011).
- One branch per task off `main`. **The user makes all commits** and merges.
- Refactor in the same pass when small; anything deferred goes in `docs/tech-debt.md`.

## Tasks: vertical slices
Each slice delivers one thing a customer or the kitchen can do, end to end: a service endpoint, the CLI action that calls it, tests for both, and a step in the README manual guide. A slice is done when its CLI action works against the running Docker service.

The CLI is driven by typed commands read from stdin, so a test can script a whole session and assert on the output.

Each slice is one branch off `main`. Within it, tests come first and the author reviews the finished slice (ADR-0011, amended).

| # | Branch | Service (API) | CLI action | Min |
|---|---|---|---|---|
| 0 | `docs/plan-and-scaffold` | none | none | 10 (done) |
| 1 | `feat/show-menu` | Seed file to SQLite (versioned); `GET /menu`; Dockerfile and `compose.yaml` | `menu`: prints sizes, toppings, categories | 25 |
| 2 | `feat/price-pizzas` | `POST /quotes`: lines (size, toppings, doubles, quantity), limits, subtotal, description | `add`, `remove`, `show`: running total after each change; shows "out of date" when unreachable | 35 |
| 3 | `feat/tax-and-tip` | Quote adds tax, tip (dollars or percent), rounding | `tip $X` / `tip Y%` / `tip none` | 15 |
| 4 | `feat/promo-codes` | Quote accepts one promo; SAVE5 threshold; conflict and inactive messages | `promo CODE` / `promo none` | 20 |
| 5 | `feat/submit-order` | `POST /orders` with `Idempotency-Key` and expected total; SQLite orders | `send`: prints order ID; repeating `send` with the same key returns the same ID | 25 |
| 6 | `feat/order-lifecycle` | `GET /orders/{id}`, `PUT /orders/{id}` (versioned), `POST /orders/{id}/cancel`, `POST /kitchen/orders/{id}/advance` | `status <id>`, `edit <id>`, `cancel <id>`, `kitchen advance <id>` | 35 |
| 7 | `feat/auto-advance` | `--auto-advance <duration>` start flag; timer calls the kitchen path | `status <id>` shows progress over time | 15 |
| 8 | `feat/resume-after-restart` | none (uses the existing API) | On start, lists unsent and unconfirmed orders from the local state file and offers to resend with the saved key | 15 |
| 9 | `docs/write-up` | none | none | 15 |

Total: about 200 minutes, against the 150-minute target and the 3-hour brief. This needs a decision before task 1; see the cut order below.

**Cut order if time runs short:** slice 7 (timer), then slice 8 (resume), then trim slice 4 to SAVE5 only. Slices 1–6 and 9 are required, because they hold the pricing and lifecycle the brief grades most.

**Definition of done for each slice:**
- Domain and API tests for the behaviour, written first and failing before the code.
- A scripted CLI session test (stdin in, output out) for the CLI action.
- The README manual guide has a new step for the slice, with the expected output.
- `docker compose up --build` runs the slice's service behaviour, and the CLI action works against it.

## Tests (invariants)
- Quoted total equals charged total.
- Shown amounts add up to the total; half-cent cases round up.
- SAVE5 boundary at $20.00 and $20.01; a second promo is refused.
- A new size, topping or category is priced from data alone.
- Retried and concurrent submits with one key create one order.
- Cancel racing kitchen start: exactly one succeeds.
- Status never skips or goes backwards.

## Verification
- `dotnet test` passes.
- `docker compose up --build`, run the CLI: build an order, apply each promo and tip mode, submit, advance via the kitchen endpoint, confirm cancel is refused.
- Stop the container mid-session and check the stale-total message; restart it and check orders persist.

## Repository notes
- The repo is on `master` with no commits; the base branch will be `main`.
- `.gitignore` excludes `.claude/` and the take-home `.docx`; the rest of `docs/` is committed.
- Docker Desktop must be running before slice 1 (the first slice that starts the service in Docker).
