# ADR-0002: Only the service calculates prices

- Status: Accepted
- Date: 2026-12-29

## Context
The total the customer sees while building must equal the total the restaurant charges. Pricing logic in two places (CLI and service) can drift in rounding, menu version or rule changes.

## Decision
- The service is the only place prices are calculated.
- The client asks the service for a quote (`POST /quotes`) after every change and shows the returned total.
- If the service is unreachable, the client shows the last total, marked out of date, and does not calculate.
- Submit and update carry the total the customer saw. If the service's total differs, it rejects the request and returns the new quote.

## Consequences
- No total can be shown while the service is down; the stale-total message covers this.
- Pricing code exists once, in `Domain`, and is tested once.
- A future web UI needs no pricing code.
