# Quality record: <plan> cycle <N> (`<branch>`)

- **Date merged**: YYYY-MM-DD
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...`)
- **Scope**: one or two sentences.
- **ACs**: AC-NN.n, ...

## Agent runs

Sub-agent figures as the harness reports them when the run ends. Main Session from `node scripts/session-usage.mjs <session-id-prefix>`: active time with wall-clock in brackets; tokens split because Main Session cache reads are not comparable with sub-agent totals.

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-...` | whole cycle | | output / fresh input / cache read | |
| Sub | `backend-dev` | Sonnet | implementation | | | |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | | | |

## Audit findings

Severity: `must-fix` / `should-fix` / `nit`. Resolution: `fixed` (by whom), `deferred → <cycle>`, `accepted by the human` (date; only after the human explicitly accepted that finding), or `not a defect` (with the reason). Nothing else.

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | | `path:line` | | |

## Diff size

From `node scripts/diff-size.mjs main...<branch>` before the merge (or `<merge>^1..<merge>` after it). Only hand-written production files count toward the cycle limit of about 10 (AGENTS.md §4 Phase 3). Context, not a target: never split, pad or squeeze a change to move these numbers.

| Category | Files | Lines + / − |
|---|---|---|
| production | | |
| tests | | |
| generated | | |
| docs | | |

Hand-written production files: n (within / over the limit of about 10; if over, why it was not split at Gate 1).

## Time

From `node scripts/session-usage.mjs <session-id-prefix>` at hand-over. Sub-agent elapsed times are in "Agent runs"; their runs show up here as background waiting.

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| | | | |

Longest Main Session tool calls (top 3 from the script):
-

Speed-ups for the next cycle: 0-3 bullets, each with the change, the expected saving and why quality is unchanged (same checks, same evidence). "None" if none. Proposals only: a change to a gate or a rule needs the human's approval at a gate.

## Changes to existing tests

Each existing test whose setup or expectation changed, and why no assertion was weakened. "None" if none.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | |
| Backend tests | unit / integration |
| Frontend lint, type-check, tests, build | tests count |
| Browser E2E | n/n or "not run (no user-facing change)" |
| Pipeline on `main` | run id, result |

## Human decisions at the gates

Anything the human decided, accepted or redirected at Human Gate 1 or 2 in this cycle.
