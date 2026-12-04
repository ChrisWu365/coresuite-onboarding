# Quality record: Robustness cycle 2 (`feat/robustness-2`)

- **Date merged**: 2026-12-04
- **Plan**: robustness plan, `.ai/current-plan.md` (cycle 2)
- **Scope**: frontend error handling: router error and not-found pages, QueryClient retry policy (5xx / network only, at most twice), status-carrying error classes, "Candidate not found." on 404.
- **ACs**: AC-01.29, AC-01.30, AC-01.31, AC-02.39

Backfilled on 2026-12-04 from the plan's outcome notes when quality records were introduced; the individual findings were not itemised at the time.

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. E2E and the `session-usage.mjs` follow-up) | 20 min 20 s active (wall 1 h 14 min) | output 26,562 / fresh input 83,152 / cache read 3,984,722 | 41 |
| Sub | `frontend-dev` | Sonnet | implementation | 4 min 10 s | 55,751 | 13 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 3 min 49 s | 38,346 | 5 |
| Sub | `frontend-dev` (resumed) | Sonnet | audit fix round | 3 min 19 s | 66,734 (includes re-read context) | 6 |

## Audit findings

No blockers; 3 should-fix and 2 nits, all fixed in one round by the resumed `frontend-dev` (not itemised at the time).

## Changes to existing tests

Per-page retry workarounds removed; tests use `retry: false` through `src/test/render-app.tsx`.

## Gates

| Gate | Result |
|---|---|
| Backend | not affected |
| Frontend lint, type-check, tests, build | green, 317 tests |
| Browser E2E | 8 / 8 |
| Pipeline on `main` | success |

## Human decisions at the gates

- "Candidate not found." text confirmed.
- Standing permission to stop and restart the human's local stack for E2E.
