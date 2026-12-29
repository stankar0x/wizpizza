# ADR-0011: TDD and git workflow

- Status: Accepted
- Date: 2026-12-29

## Context
The brief evaluates judgment and invariant-focused testing. The author wants to practise test-first development and to review each change before it is committed.

## Decision
- Red, green, refactor. A behaviour starts as a failing test.
- Each task is a branch off `main`, named by type and topic (`feat/…`, `docs/…`).
- The author makes all commits and merges. Agents do not commit, merge or push.
- Work pauses twice per task: after the failing tests (for review and commit) and after the tests pass (before refactoring).
- Refactoring happens only when the author approves it. Anything deferred goes in `docs/tech-debt.md`.
- Commit history is kept reviewable: tests and implementation in separate commits where practical.

## Consequences
- More pauses for review; slower, but each step is inspectable.
- Some refactoring may stay as recorded debt because of the timebox.
