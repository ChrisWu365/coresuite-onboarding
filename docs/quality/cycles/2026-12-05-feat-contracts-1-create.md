# Quality record: Slice 04 cycle 1 (`feat/contracts-1-create`)

- **Date merged**: 2026-12-05
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-slice-04-contracts.md`)
- **Scope**: `contracts` table and the full `Stateless` contract state machine; create (PDF + title), list and cancel endpoints; contracts section on the employee page with upload and cancel dialogs.
- **ACs**: AC-04.1, 04.2, 04.4, 04.5, 04.9, 04.12, 04.14, 04.16, 04.17, 04.18 (create / list / cancel). AC-04.3 deferred to Slice 06 (Gate 1 decision 1).

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. Slice 04 Phase 1 and the quality 1 pipeline fix) | 19 min 38 s (wall 5 h 20 min) | 39,837 / 329,464 / 6,708,500 | 50 |
| Sub | `backend-dev` | Sonnet | implementation | 12 min 39 s | 148,523 | 48 |
| Sub | `frontend-dev` | Sonnet | implementation | 7 min 6 s | 79,014 | 25 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 10 s | 77,400 | 12 |
| Sub | `backend-dev` | Sonnet | fix round (F1, F6, F7) | 3 min 15 s | 155,971 | 4 |
| Sub | `frontend-dev` | Sonnet | fix round (F2) | 2 min 0 s | 81,993 | 4 |
| Sub | `backend-dev` (fresh) | Sonnet | Gate 2 decision: `FullySigned` → `Signed` | 6 min 11 s | 25,294 | 10 |
| Sub | `frontend-dev` | Sonnet | Gate 2 decision: regenerate types, rename | 2 min 7 s | 83,184 | 1 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | must-fix | `backend/tests/CoreSuite.IntegrationTests/ContractKit.cs:69-76` | `SetStatusAsync` set `status` by raw SQL (AGENTS §6 red line) and built impossible rows (signed document on Sent / Cancelled / Expired, copied from the unsigned one) | fixed (backend-dev): `MoveToAsync` drives the entity's own transitions with a real `SignedContracts` document |
| F2 | should-fix | `frontend/src/features/hr/contracts/upload-contract-dialog.tsx:36-37` | Upload invalidated only the contracts list, so the employee's Documents section stayed stale | fixed (frontend-dev): `employeeDetailKey` moved to `src/api/query-keys.ts` and invalidated too; test extended |
| F3 | should-fix | `backend/src/Modules/CoreSuite.Modules.Hr/Features/Contracts/CancelContract/CancelContract.cs:21-29` | A `Sent` contract past its sign-by date (effective `Expired`) can be cancelled | deferred → Slice 04 cycle 2 (lazy-expiry write handling; in the plan's cycle 2 scope with a test) |
| F4 | should-fix | `backend/tests/CoreSuite.UnitTests/helpers.txt` | Stray untracked scratch file | fixed (Main Session deleted it) |
| F5 | should-fix | `backend/src/Modules/CoreSuite.Modules.Hr/Features/Contracts/CreateContract/CreateContract.cs:55-58` | The 409 `employee_not_eligible` path has no HTTP test; `Active` not yet allowed | deferred → Slice 06 (needs the lifecycle statuses; in the plan's open items) |
| F6 | nit | `backend/src/Modules/CoreSuite.Modules.Hr/Contracts/Contract.cs:10` | Doc comment named the wrong status | fixed (backend-dev) |
| F7 | nit | `backend/tests/CoreSuite.IntegrationTests/ContractCancelTests.cs:255-278` | Cancel-twice and 404 tests lacked `[Trait("AC", ...)]` | fixed (backend-dev; AC-04.12 trait added to `ContractFinalStatusTests` too) |

## Diff size

`node scripts/diff-size.mjs` (working tree vs `main`) before the commit.

| Category | Files | Lines + / − |
|---|---|---|
| production | 29 | +975 / −35 |
| tests | 11 | +1350 / −0 |
| generated | 5 | +1659 / −0 |
| docs | 4 | +67 / −11 |

Hand-written production files: 29 (over the limit of about 10). Gate 1 split Slice 04 into three cycles by AC group, but cycle 1 still carried the entity, the full state machine, three endpoints and a new frontend section (12 backend, 13 frontend files incl. two helper moves to `features/hr/shared/`). Cycles 2 and 3 are narrower (send + dialog; signed upload + dialog + E2E).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 5 h 20 min | 19 min 38 s | 4 h 28 min | 32 min 28 s |

Longest Main Session tool calls:
- 4 min 5 s: Bash: Re-run gates 1-3 sequentially (after the Gate 2 rename)
- 2 min 18 s: Bash: Gate 2: backend test suite
- 1 min 23 s: Bash: Gate 3: frontend lint, type-check, tests, build

Speed-ups for the next cycle (proposals):
- Size the cycle at Gate 1 by production files, not by AC groups alone: count the files the design implies (here about 25) and split until each cycle is near 10. Saves one oversized review; the same checks run.
- When a dev run hits an analyzer naming rule (CA1720 here), report it before renaming domain terms, so the decision is made once at Gate 1 or by message instead of a rename round after Gate 2 (about 10 min of sub-agent and gate time). The same build rule stays enforced.

## Changes to existing tests

None. The frontend moved `showServerErrors` and extracted `useDocumentDownload` into `features/hr/shared/`; existing tests were not changed and still pass.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors (`--no-incremental`) |
| Backend tests | 379 / 418 (was 344 / 391) |
| Frontend lint, type-check, tests, build | 354 tests (was 327) |
| Browser E2E | 8/8 (run before the Gate 2 rename; the rename changes only an enum value that no E2E spec covers yet) |
| Pipeline on `main` | run 47440018902: success (backend, frontend, e2e, sonar, deploy all green, 8 min 25 s) |

## Human decisions at the gates

- Gate 1 (2026-12-05): design approved with the three recommended defaults (allowed-status set, AC-04.3 test in Slice 06; extend `IEmailSender`; `expires_on date`).
- Gate 2 (2026-12-05): keep the domain term `Signed`; the human approved one targeted `[SuppressMessage("Naming", "CA1720", Justification = ...)]` on `ContractStatus.Signed` (CA1720 false positive), instead of the dev run's rename to `FullySigned`. Routes keep the `/api/admin/...` prefix. `Send` rejecting a non-future `expiresOn` kept (AC-04.6).
