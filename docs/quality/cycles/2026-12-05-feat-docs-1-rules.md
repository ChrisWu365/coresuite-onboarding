# Quality record: Docs cycle 1 (`feat/docs-1-rules`)

- **Date merged**: 2026-12-05
- **Plan**: `.ai/current-plan.md` (archived as `docs/plans/2026-12-05-docs.md`)
- **Scope**: Conventions from the archived plans promoted into `docs/rules/` (error contract, persistence and locks, architecture tests, analyzers, test techniques, E2E pitfalls, frontend errors and retries, ratchet rule), drifted rule text fixed, new `05-golden-sample.md`, AGENTS.md §2 pointer, §3 item 5 and §7 step 7a. Docs only.
- **ACs**: AC-D.1 to AC-D.9

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (wrote the docs) | 10 min 13 s active (wall since 16:17Z) | 31,648 / 121,573 / 5,484,729 | 46 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 2 min 43 s | 76,577 | 19 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `docs/rules/03-verification.md` §4 | Local `/api/health` recipe (environment fact) and an unsourced "Main Session runs every spec" process rule | fixed (Main Session): generic "wait until the stack answers"; spec-run rule reworded to the Slice 02 cycle 4 note (dev agent if it can, otherwise Main Session) |
| F2 | should-fix | `docs/rules/01-backend-dotnet.md` §4 | "Catch `DomainException` only when it carries a field" contradicts `AssignSite.cs` / `EndAssignment.cs` | fixed (Main Session): handler may catch around the entity call and return `exception.Error`; no catch that only re-maps to the same response |
| F3 | nit | `docs/rules/01-backend-dotnet.md` §2 tree | SharedKernel list omits `AuditInterceptor`, `ICurrentUser` | fixed (Main Session) |
| F4 | nit | `docs/rules/01-backend-dotnet.md` §5 | "Hand-written migration needs its snapshot checked in the audit" unsourced | not a defect: recorded in `docs/plans/2026-12-04-robustness.md` cycle 3b outcome ("snapshot verified by the audit") |

Auditor side note (not a finding): `04-domain-rules.md` requires `Stateless` for `Employee.LifecycleStatus`, which has none yet; future-facing rule for Slice 06, unchanged.

## Diff size

From `node scripts/diff-size.mjs` on `3e91f2b^1..3e91f2b` (backfilled 2026-12-05).

| Category | Files | Lines + / − |
|---|---|---|
| production | 0 | +0 / −0 |
| tests | 0 | +0 / −0 |
| generated | 0 | +0 / −0 |
| docs | 12 | +275 / −20 |

Hand-written production files: 0 (within the limit of about 10).

## Time

From `node scripts/session-usage.mjs 64d74a95` (backfilled 2026-12-05); snapshot taken 2026-12-05 while the session continued with the quality metrics cycle (after the merge), so the figures are approximate.

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 51 min 48 s | 19 min 56 s | 28 min 11 s | 3 min 42 s |

Longest Main Session tool calls:
- 1 min 10 s: Bash: Run the frontend gates
- 0 min 20 s: Bash: Commit, merge into main, push, check for a pipeline run
- 0 min 9 s: Bash: Record cycle in plan file and run gates sequentially

Speed-ups for the next cycle: not assessed (backfilled).

## Changes to existing tests

None.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 errors |
| Backend tests | 344 unit / 391 integration, 0 failures |
| Frontend lint, type-check, tests, build | green, 327 tests (re-run separately after the first run was stopped for low system memory) |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | none expected (docs-only paths are ignored) |
| Path check (AC-D.9) | every file path named in `docs/rules/` and `AGENTS.md` exists |

## Human decisions at the gates

- Gate 1 (2026-12-05): Q1-Q3 defaults approved (environment facts stay in the plan; ratchet rule in `03` §7; golden sample mandatory before a new slice).
- Re-run of the frontend gates after the memory stop: approved by the human.
- Gate 2 (2026-12-05): APPROVED; merged and plan archived.
