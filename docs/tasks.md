# Task progress

Running total for the build. The full task definitions are in [PLAN.md](PLAN.md#tasks-vertical-slices); this file tracks status only.

**Done: 10 of 10** (slice 0 plus slices 1–9). **Left: 0.**

| # | Task | Branch | Status | Commits on `main` |
|---|---|---|---|---|
| 0 | Plan and scaffold | `docs/plan-and-scaffold` | Done | `4baba8a`, `c77d1e9` |
| 1 | Show menu | `feat/show-menu` | Done | `418df49`, `5c2251f` |
| 2 | Price pizzas and build an order | `feat/price-pizzas` | Done | `7628e20`, `9373295` |
| 3 | Tax and tip | `feat/tax-and-tip` | Done | `8a7ce68`, `0eba1c9` |
| 4 | Promo codes | `feat/promo-codes` | Done | `609b283`, `f5f5746` |
| 5 | Submit order | `feat/submit-order` | Done | `1c1c832`, `8bed305` |
| 6 | Order lifecycle | `feat/order-lifecycle` | Done | `ecbe959`, `eebcd0b` |
| 7 | Auto-advance timer | `feat/auto-advance` | Done | `3dbc7bb`, `18b9c9b` |
| 8 | Resume after restart | `feat/resume-after-restart` | Done | `e2c14ad`, `7964012` |
| 9 | Write-up | `docs/write-up` | Done | `55b3b57`, `6f3cf33` |

## Bonus (not in the plan)

| # | Task | Branch | Status | Commits on `main` |
|---|---|---|---|---|
| B | Web UI in TypeScript and React (ADR-0012) | `feat/web-ui` | In progress (UI tests pass; container build not verified yet) | |
| C | Promo codes can be enabled and disabled (expired) from the seed, the API and the CLI. Showcases adding a feature through every layer without changing the order rules (ADR-0013) | `feat/promo-expiry` | Built and tested: 192 service tests pass; seed version 4 with `SUMMER20` disabled; web UI screen not yet; commit and merge pending | |

## Cut order if time runs short

1. Slice 7 (auto-advance timer)
2. Slice 8 (resume after restart)
3. Trim slice 4 to SAVE5 only

Slices 1–6 and 9 are required.

## Update rule

When a task is finished and merged, change its status to Done, add its commit hashes, and update the running total at the top.
