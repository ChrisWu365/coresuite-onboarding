# Quality record: Slice 06 cycle 1a (`feat/lifecycle-1a-activation`)

- **Date merged**: 2026-12-06
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...`)
- **Scope**: Employee activation backend: `Stateless` lifecycle machine (Activate only), `ActivationReadiness` guards with an admin override, `POST /api/admin/employees/{id}/activate`, `Active` eligibility for contracts and H&S, CsCheck (approved at Gate 1b) with the AC-06.2 property test.
- **ACs**: AC-06.1, 06.2, 06.3, 06.4, 06.5, 06.18 (activate endpoint); AC-04.1 / AC-05.8 for `Active`.

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. Phase 1 design and the 3e pipeline record) | 12 min 10 s (1 h 8 min wall, before the merge) | 25,439 / 96,092 / 3,513,881 | 31 |
| Sub | `backend-dev` | Sonnet | implementation | 31 min 56 s | 159,952 | 72 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 2 min 20 s | 52,276 | 6 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `Features/Employees/ActivateEmployee/ActivateEmployee.cs:33` | Lock mutation evidence (`03-verification.md` §3) not visible in the diff. | fixed (Main Session): evidence recorded here. The backend-dev replaced `LockEmployeeByIdAsync` by a plain read; `Activating_waits_for_the_row_lock_of_the_employee` and `An_h_and_s_assignment_in_flight_is_seen_by_the_readiness_check` both failed; the lock was restored. |
| F2 | nit | `backend/tests/CoreSuite.UnitTests/EmployeeActivationTests.cs` (property test) | Expected item list recomputed with the same logic as `ActivationReadiness.Evaluate`. | not a defect: the literal item texts and order are pinned by `Readiness_lists_the_unmet_items_in_a_fixed_order` and the integration tests. |
| F3 | nit | `Features/Employees/ActivateEmployee/ActivateEmployee.cs:46` | `DateTimeOffset.UtcNow` read directly. | not a defect: same as every other handler; no clock abstraction exists in the codebase. |

## Diff size

From `node scripts/diff-size.mjs` (working tree vs `main`, before the commit).

| Category | Files | Lines + / − |
|---|---|---|
| production | 12 | +239 / −9 |
| tests | 9 | +608 / −3 |
| generated | 2 | +290 / −5 |
| docs | 4 | +61 / −5 |

Hand-written production files: 12 (over the limit of about 10 by the two one-line package files `Directory.Packages.props` and `CoreSuite.UnitTests.csproj` for CsCheck, and the type-check-forced `lifecycle-status-badge.tsx`; 9 code files otherwise).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 8 min | 12 min 10 s | 20 min 8 s | 35 min 45 s |

Longest Main Session tool calls:
- 3 min 55 s Gate 2: backend test suite
- 1 min 28 s Gate 3: frontend gates
- 0 min 2 s Gate 1: backend build

Speed-ups for the next cycle: None.

## Changes to existing tests

- `ContractFinalStatusTests`: now asserts `Active` is allowed a new contract and `OffboardingInProgress` / `Inactive` are not; existing assertions kept.
- `HsAcknowledgementTests`: the exact-set assertion on `AllowedStatuses()` now expects `{OnboardingInProgress, Active}` (compared after `.Order()`), plus negative checks for `OffboardingInProgress` / `Inactive`. Nothing weakened.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 435 / 590 |
| Frontend lint, type-check, tests, build | 461 |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | success (run 47561235886: backend, frontend, e2e, sonar, deploy) |

## Human decisions at the gates

- Gate 1b (2026-12-06): design APPROVED; CsCheck approved for test projects only; offboarding notes encrypted at rest; six-cycle split.
- Gate 2 (2026-12-06): APPROVED, including the deviations: only the Activate trigger configured this cycle (offboarding triggers in 2a); an override reason given when nothing is unmet succeeds with a null audit reason; the route carries the `/api/admin/` prefix of `AdminControllerBase`; `DrainOutboxAsync()` after an assign-all test.
