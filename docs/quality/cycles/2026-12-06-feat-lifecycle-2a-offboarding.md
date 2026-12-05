# Quality record: Slice 06 cycle 2a (`feat/lifecycle-2a-offboarding`)

- **Date merged**: 2026-12-06
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...`)
- **Scope**: Offboarding backend: `StartOffboarding` / `CompleteOffboarding` triggers, migration `AddEmployeeOffboarding` (`offboarding_date`, `end_date`, encrypted `offboarding_notes`), `POST /api/admin/employees/{id}/offboarding` and `/offboarding/complete`, completion ends active site assignments (lock order employee → sites → assignments), `AssignSite` refuses `Inactive`, `EmployeeDetail` offboarding fields, and the Slice 06 open-item tests that need an ineligible employee.
- **ACs**: AC-06.6–06.12, 06.18 (offboarding endpoints); AC-04.3 (contract 409), AC-05.8, 05.11, 05.15, 05.23 open items.

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle | 8 min 10 s (43 min 55 s wall, before the hand-over) | 51,366 / 8,303 / 1,133,666 | 14 |
| Sub | `backend-dev` | Sonnet | implementation | 27 min 9 s | 172,075 | 47 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 20 s | 62,456 | 9 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `Features/Employees/Offboarding/CompleteOffboarding.cs:33` | The unlocked read of the site ids before the locks is race-free, but the comment does not say why. | fixed (Main Session): comment explains that `AssignSite` takes the employee lock first and a site deactivation can only end rows. |
| F2 | should-fix | `.ai/current-plan.md` (design, cycle list) | Plan names the column `offboarding_notes_ciphertext`; the code names it `offboarding_notes`, matching the protected-field convention (`<column>_ciphertext` is only the shadow property). | fixed (Main Session): plan text corrected. |
| F3 | should-fix | lock helpers | Mutation evidence (`03-verification.md` §3) not visible in the diff. | fixed: evidence recorded below from the backend-dev run. |
| F4 | nit | `CompleteOffboarding.cs` site-name query | `assignments.Select(...).Contains` built inside the EF expression. | fixed (Main Session): hoisted into a local `Guid[]`. |

Mutation evidence (each lock removed, test seen failing, lock restored):
- Employee lock in `StartOffboardingHandler`: `Starting_waits_for_the_row_lock_of_the_employee` failed.
- Employee lock in `CompleteOffboardingHandler`: `Completing_waits_for_the_row_lock_of_the_employee` and `Two_simultaneous_completions...` failed.
- `LockSitesForUseAsync`: `Completing_waits_for_a_site_that_is_being_changed` failed.
- `LockActiveAssignmentsOfEmployeeAsync`: `Completing_waits_for_an_assignment_row_that_is_held_by_another_transaction` and `Completing_waits_for_the_assignment_lock_and_does_not_end_an_assignment_ended_meanwhile` failed.
- Existing `FOR SHARE` in `EmployeeShareLocks`: `The_sender_waits_for_a_status_change_in_flight_and_then_refuses_the_send` failed.

## Diff size

From `node scripts/diff-size.mjs` (working tree vs `main`, before the commit).

| Category | Files | Lines + / − |
|---|---|---|
| production | 12 | +227 / −2 |
| tests | 9 | +780 / −2 |
| generated | 5 | +1596 / −0 |
| docs | 3 | +7 / −2 |

Hand-written production files: 12 (over the limit of about 10 by two: the new `Offboarding/` folder holds two handler files; `DependencyInjection.cs` and `AuditLog.cs` are registration / constant lines).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 43 min 55 s | 8 min 10 s | 7 min 27 s | 28 min 18 s |

Longest Main Session tool calls:
- 4 min 54 s Gates 1-2: backend build and tests
- 1 min 31 s Gate 3: frontend gates

Speed-ups for the next cycle: None.

## Changes to existing tests

- `FieldEncryptionBindingTests`: plain-column list gains `EndDate`, `OffboardingDate`; encrypted list gains `offboarding_notes`. Nothing weakened.
- `EmailOutboxCancelTests.A_refused_copy_cancels_nothing`: extended with the 409 `employee_not_eligible` path (open item).
- `frontend/src/test/employees.tsx`: detail fixture gains the three new nullable fields (type-check).

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 435 / 622 |
| Frontend lint, type-check, tests, build | 476 |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | success (run 47569838813: backend, frontend, e2e, sonar, deploy) |

## Human decisions at the gates

- Gate 2 (2026-12-06): APPROVED, including the deviations: column `offboarding_notes` (protected-field convention); completion share-locks the employee's sites before the assignments; 12 production files (not split).
