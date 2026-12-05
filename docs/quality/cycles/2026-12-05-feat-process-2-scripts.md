# Quality record: process cycle 2 (`feat/process-2-scripts`)

- **Date merged**: 2026-12-05
- **Plan**: `.ai/current-plan.md` (process cycle before Slice 04 cycle 3; no slice ACs)
- **Scope**: audit finding F3 of process cycle 1: `scripts/watch-run.mjs` (pipeline watch) and `scripts/e2e.mjs` (isolated-stack browser E2E gate) replace the shell loops and env-prefixed commands that matched no allow rule; AGENTS.md §4 Phase 4 and §5 gate 4, `docs/rules/03-verification.md` and the plan's E2E recipe point at them.
- **ACs**: none (process change approved by the human, 2026-12-05)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (implementation by the Main Session: two Node scripts, no backend / frontend change) | 6 min 6 s to the audit fixes (wall 6 min 43 s) | 17,688 / 65,375 / 1,994,171 | 25 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 0 min 37 s | 26,094 | 1 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | nit | `scripts/e2e.mjs` SIGINT handler | Ctrl+C during the health wait was swallowed; cleanup only after up to 180 s. | fixed (Main Session: `interrupted` flag ends the wait, cleanup runs at once) |
| F2 | nit | `scripts/e2e.mjs` `run()` | A spawn error (ENOENT) thrown inside `finally` would skip the local-stack restart. | fixed (Main Session: `run()` reports the error and returns 1, never throws) |
| F3 | should-fix | `scripts/e2e.mjs` `.env` reader | Hand-rolled `.env` parsing differs from Compose (inline comments, `$` interpolation, escapes), so Playwright could get a different password than the stack. | fixed (Main Session: the account comes from `docker compose config --format json`, the values the stack itself gets; no parser left) |
| F4 | nit | `scripts/e2e.mjs` Playwright run | A failing login spec could print the filled password in Playwright's call log, report or trace. | not a defect: the script never prints it (checked on two runs); CI uses throwaway credentials generated per run; locally the report and traces are gitignored and sit next to `.env`, which already holds the password in plain text |
| F5 | nit | `scripts/e2e.mjs` npm spawn | `shell: true` with an args array triggers Node 24's DEP0190 warning. | fixed (Main Session: `cmd.exe /d /s /c npm ...` via `ComSpec`, no shell option) |
| F6 | nit | `scripts/watch-run.mjs` error retry | A wrong run id or missing `gh` login was retried 10 × 30 s before failing. | fixed (Main Session: 404 / not found / login / ENOENT exit at once; checked with run id 1, exit 1 in 0.7 s) |
| F7 | nit | AGENTS.md §5 gate 4, plan open item | Restart is only "if it was running"; exit 1 on start / health failure undocumented; plan said "uncommitted on `main`". | fixed (Main Session) |

## Diff size

| Category | Files | Lines + / − |
|---|---|---|
| production | 3 | scripts +166 / −0 before the audit fixes; `.claude/settings.json` +2 (by the human) |
| tests | 0 | +0 / −0 |
| generated | 0 | +0 / −0 |
| docs | 5 | +7 / −7 (plus this record) |

Hand-written production files: 2 (`scripts/watch-run.mjs`, `scripts/e2e.mjs`), within the limit.

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 6 min 43 s to the audit fixes | 6 min 6 s | 0 min 6 s | 0 min 30 s |

Longest Main Session tool calls:
- 1 min 29 s: first full `node scripts/e2e.mjs` run
- 1 min 6 s: re-run of `node scripts/e2e.mjs` after the audit fixes
- 0 min 15 s: writing `scripts/watch-run.mjs`

Speed-ups for the next cycle: once the human adds the two allow rules, the E2E gate and the pipeline watch run without a permission prompt (the point of this cycle).

## Changes to existing tests

None.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | skipped (no `backend/` change) |
| Backend tests | skipped (no `backend/` change) |
| Frontend lint, type-check, tests, build | skipped (no `frontend/` change) |
| Browser E2E | 8/8 via `node scripts/e2e.mjs`, twice (before and after the audit fixes); stack removed, local stack restarted, password absent from the output |
| Pipeline on `main` | failed: run 47468883883, `sonar` (backend, frontend, e2e green; deploy skipped). Quality gate `new_security_rating` C from `jssecurity:S8705` at `scripts/watch-run.mjs:24` (the raw run-id argument reached `execFileSync`; the regex check is not a recognised sanitiser). Fixed on `feat/process-2-sonarfix`: only a decimal string rebuilt from the parsed number reaches `gh`. Missed by the audit and by local gates, since Sonar runs only in CI. Fix merge run 47475813560: S8705 cleared, gate still failed (`new_security_rating` B) on three S4036 PATH-lookup findings (`scripts/e2e.mjs:50`, `:84`, `scripts/watch-run.mjs:28`) that the Gate 2 summary should have named (`03-verification.md` §5); handed to the human to review as Safe. The human accepted them in SonarCloud; re-run of the failed jobs **succeeded** (sonar, deploy green). |

## Human decisions at the gates

- Gate 1 (2026-12-05, process cycle 1 Gate 2): scope approved as the deferred F3.
- Gate 2 (2026-12-05): approved; the human added `Bash(node scripts/watch-run.mjs:*)` and `Bash(node scripts/e2e.mjs)` to `.claude/settings.json` (committed with this cycle).
