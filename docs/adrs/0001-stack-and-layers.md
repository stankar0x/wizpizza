# ADR-0001: C# / .NET 11 and layered architecture

- Status: Accepted
- Date: 2026-12-29

## Context
The take-home allows any stack. The order service and the order builder must be separate processes, the builder must later be replaceable by a web UI, and money must be exact. SOLID principles apply to all code.

## Decision
- C# on .NET 11; ASP.NET Core minimal API for the service; xUnit for tests.
- Projects: `Domain` (pricing and order rules), `Application` (use cases and interfaces), `Infrastructure` (SQLite, seed), `Api` (HTTP), `Contracts` (request and response types shared with clients), `ApiClient` (HTTP client used by UIs), `Cli` (console screens only).
- Dependencies point inward. `Domain` depends on nothing. UIs depend only on `ApiClient` and `Contracts`.

## Consequences
- Seven projects is more setup than a single project, but each SOLID boundary is enforced by the compiler.
- A future web UI reuses `ApiClient` and `Contracts` and changes nothing in the service.
- `decimal` is available natively for money (see ADR-0003).
