# Agent instructions

Read these first, in order:
1. `docs/PLAN.md`: requirements and the task list.
2. `docs/adrs/README.md` and the ADRs it links to.

A change of decision needs a new or updated ADR before code changes.

## Rules
- **SOLID in all code**, including code written to reach green.
- **Test first.** Write the tests before the code, run them to see them fail for the right reason, then write the code until they pass. No review pause between these steps. Refactor in the same pass when the change is small; anything left over goes in `docs/tech-debt.md`.
- **One branch per task**, off `main`, named `feat/…` or `docs/…`.
- **Agents never commit, merge or push.** The author does all of that.
- **Dependencies point inward.** `Domain` depends on nothing. UIs depend only on `ApiClient` and `Contracts`.
- **Money is `decimal`.** Only the service prices orders. Menu values come from data, not constants in code (except the fixed limits in ADR-0006).
- **Manual test guide.** Each task that changes behaviour updates the "Run and test it manually" subsection in `README.md`.

## Commands
- Build: `dotnet build`
- Test: `dotnet test`
- Service: `docker compose up --build`
- CLI: `dotnet run --project src/WizPizza.Cli`
