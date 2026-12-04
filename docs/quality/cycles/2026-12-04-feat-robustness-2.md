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

## Diff size

From `node scripts/diff-size.mjs` on `640dcee^1..640dcee` (backfilled 2026-12-05).

| Category | Files | Lines + / − |
|---|---|---|
| production | 24 | +148 / −80 |
| tests | 10 | +158 / −23 |
| generated | 0 | +0 / −0 |
| docs | 2 | +32 / −4 |

Hand-written production files: 24 (over the limit of about 10; the limit was introduced at the end of robustness 4).

## Time

From `node scripts/session-usage.mjs 1b210bf1` (backfilled 2026-12-05).

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 15 min | 20 min 46 s | 43 min 35 s | 10 min 48 s |

Longest Main Session tool calls:
- 4 min 24 s: Bash: Watch the pipeline run to completion
- 2 min 56 s: Bash: Poll pipeline status until complete
- 2 min 4 s: Bash: Watch the pipeline run for the merge

Speed-ups for the next cycle: not assessed (backfilled).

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
