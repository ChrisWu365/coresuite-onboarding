# Quality record: process cycle 1 (`feat/process-1-factory`)

- **Date merged**: 2026-12-05
- **Plan**: `.ai/current-plan.md` (process cycle between Slice 04 cycles 2 and 3; no slice ACs)
- **Scope**: make the repo alone run the human-in-the-loop workflow on any machine: rules moved out of local memory into AGENTS.md (E2E stack stop permission, `/clear` while the pipeline runs), kick-off step 0 (session start, new business requirements, fresh-machine bootstrap), Gate 1a / 1b made explicit, versioned permission allowlist in `.claude/settings.json`, repo-local `dotnet-ef` (`dotnet-tools.json`), machine-specific environment facts reworded.
- **ACs**: none (process change requested by the human, 2026-12-05)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole session incl. Slice 04 cycle 2 (subtract that record's row) | 17 min 46 s (wall 1 h 23 min) | 46,277 / 105,503 / 8,054,555 | 72 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 0 min 54 s | 28,856 | 3 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `.claude/settings.json` | `Bash(dotnet ef:*)` also allows `dotnet ef database update/drop`. | fixed (the human approved at Gate 2; edited by the Main Session) |
| F2 | should-fix | `.claude/settings.json` | Prefix allows `git push origin main:*` / `feat/:*` let trailing `--force`, `-f`, `+ref` through. | fixed (the human approved at Gate 2; edited by the Main Session) |
| F3 | should-fix | `.claude/settings.json`, AGENTS.md §4 Phase 4, §5 gate 4 | The prescribed pipeline-watch loop, health-wait loop and env-prefixed `npm run e2e` match no allow rule, so they still prompt. | deferred → process cycle 2 (`scripts/watch-run.mjs`, `scripts/e2e.mjs`, two exact allow rules) |
| F4 | should-fix | `AGENTS.md` §4 | Kick-off merged AC confirmation into Gate 1 and contradicted Phase 1; 3-5 vs at most 3 questions. | fixed (Main Session: Gate 1a ACs with 3-5 business questions, Gate 1b design with at most 3 Yes/No) |
| F5 | should-fix | `AGENTS.md` §4 step 0 | Fresh machine needs undocumented setup (`.env`, `npm ci`, Playwright browsers, `gh auth`). | fixed (Main Session: fresh-machine bootstrap list) |
| F6 | nit | `.claude/settings.json` | Deny rule hard-codes the local compose project name; `docker volume rm` not denied. | fixed (the human approved at Gate 2; edited by the Main Session) |
| F7 | nit | `AGENTS.md` §4 step 0 | No fallback for other openings; slice-to-archive mapping ambiguous. | fixed (Main Session: other openings read the plan; next item comes from the roadmap, else ask) |
| F8 | nit | `AGENTS.md` §7 step 8 | `/clear` ends the background watch; the pending run must be in the plan first. | fixed (Main Session: run id and record path go into open items before advising `/clear`) |
| F9 | nit | `.ai/current-plan.md` open items | Carry-over item was mislabelled "uncommitted on main". | fixed (Main Session) |

## Diff size

| Category | Files | Lines + / − |
|---|---|---|
| production | 2 | +61 / −1 |
| tests | 0 | +0 / −0 |
| generated | 0 | +0 / −0 |
| docs | 6 | +36 / −11 |

Hand-written production files: 2 (`.claude/settings.json`, `dotnet-tools.json`), within the limit.

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 23 min (whole session) | 17 min 46 s | 48 min 35 s | 16 min 50 s |

Speed-ups for the next cycle: none.

## Changes to existing tests

None.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | skipped (no `backend/` change); `dotnet build` of the solution ran green while checking `dotnet ef migrations list` |
| Backend tests | skipped (no `backend/` change) |
| Frontend lint, type-check, tests, build | skipped (no `frontend/` change) |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | run 47463875095: success (backend, frontend, e2e, sonar, deploy all green) |

## Human decisions at the gates

- Gate 2 (2026-12-05): APPROVED with the recommendations: tighten the allowlist (F1, F2, F6) and wrap the prompting commands in scripts in a follow-up process cycle (F3).
- 2026-12-05: the human asked to move memory-only rules into versioned files and approved all three recommendations (permission allowlist, kick-off step, machine-agnostic facts with a pinned `dotnet-ef`).
