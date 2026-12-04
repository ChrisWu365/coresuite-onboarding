# Quality record: Robustness cycle 1 (`feat/robustness-1`)

- **Date merged**: 2026-12-04
- **Plan**: robustness plan, `.ai/current-plan.md` (cycle 1)
- **Scope**: backend typed `Result` errors, one shared error mapping (`ResultControllerBase`), `DomainExceptionHandler`, unknown site on assign → 404.
- **ACs**: AC-01.27, AC-01.28, AC-03.30

Backfilled on 2026-12-04 from the plan's outcome notes when quality records were introduced; the individual findings were not recorded at the time.

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle | 14 min 55 s active (wall 1 h 29 min) | output 21,607 / fresh input 73,489 / cache read 2,454,424 | 25 |
| Sub | `backend-dev` | Sonnet | implementation | 10 min 53 s | 110,736 | 32 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 4 min 3 s | 58,378 | 11 |

## Audit findings

Audit passed with nits only (not itemised at the time).

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | nit | – | missing null guard | fixed |
| F2 | nit | six `*Responses.cs` files | using-directive ordering | deferred → gates cycle (`.editorconfig`) |

## Diff size

From `node scripts/diff-size.mjs` on `e4f482c^1..e4f482c` (backfilled 2026-12-05).

| Category | Files | Lines + / − |
|---|---|---|
| production | 30 | +207 / −205 |
| tests | 6 | +250 / −15 |
| generated | 0 | +0 / −0 |
| docs | 5 | +96 / −13 |

Hand-written production files: 30 (over the limit of about 10; the limit was introduced at the end of robustness 4).

## Time

From `node scripts/session-usage.mjs df9f3f5b` (backfilled 2026-12-05).

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 29 min | 14 min 55 s | 1 h 2 min | 12 min 44 s |

Longest Main Session tool calls:
- 6 min 31 s: Bash: (no description)
- 2 min 0 s: Bash: (no description)
- 1 min 41 s: Bash: (no description)

Speed-ups for the next cycle: not assessed (backfilled).

## Changes to existing tests

None: the existing API tests were the regression net for the response shapes and passed unchanged.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings |
| Backend tests | 310 unit / 331 integration |
| Frontend | not affected |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | success |
