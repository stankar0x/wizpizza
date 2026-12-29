# ADR-0012: Web UI (bonus) in TypeScript and React

- Status: Accepted
- Date: 2026-12-29

## Context
The brief asks for a command-line builder. A browser version of the same actions is a bonus: a reviewer can use the service without a terminal. It must do what the CLI does, with no extra features. The service already has the HTTP contract (ADR-0010), so the UI needs no new server behaviour.

The UI is also a showcase of the layered design. It is a second user interface, in a different language and framework, added on the same HTTP API. Adding it must not change the service's domain, application, or infrastructure code, and the only service-side change is none at all.

## Decision
- The UI is a single-page React app written in TypeScript, built with Vite. It lives in `web/`.
- It runs in its own container (`web` in `compose.yaml`): a Node build stage produces static files, and nginx serves them on `http://localhost:3000`.
- nginx forwards `/api/` to the order service (`api:8080`) and strips the prefix. The browser sees one origin, so the service needs no CORS settings and no change.
- The UI talks to the service only over HTTP. Its typed contract (`web/src/contracts.ts`) mirrors the wire types in `WizPizza.Contracts`, and its client (`web/src/api.ts`) mirrors `OrderServiceClient`. AGENTS.md's rule "UIs depend only on `ApiClient` and `Contracts`" means, for this UI, depending only on the HTTP contract and never on service code.
- The UI never calculates a price. Every total is the service's quote, as in the CLI (ADR-0002).
- Scope mirrors the CLI: show the menu; add, remove and show lines; set or clear a tip and a promo; send with an idempotency key, with the price-change confirmation and retries; look up an order; edit and save a placed order; cancel; advance in the kitchen. The draft is kept in the browser's local storage and offered again after a reload, as the CLI does with its state file (ADR-0008).
- Layout: a header with the name WizPizza, a navigation menu (Order builder, Look up order), labels, text boxes and buttons. CSS only for alignment and the navigation. No styling library, no routing library.
- Tests: Vitest with React Testing Library, written before the code (AGENTS.md).

## Consequences
- The repository gains a Node toolchain. The UI's build and tests run in Node; the service's run in .NET. Each keeps its own rules.
- Two clients (CLI and UI) exist, so the wire types are written twice. A change to `Contracts` must be made in `web/src/contracts.ts` too. The UI tests check the shapes they use.
- The UI is optional. Nothing in the service or the CLI depends on it.
