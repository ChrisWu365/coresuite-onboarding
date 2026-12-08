# Slice 17 retrospective: Activation queue

- **Slice doc**: `docs/slices/17-activation-queue.md` (ACs AC-17.1–17.16, plus AC-17.15a)
- **Branch(es)**: `feat/17-activation-queue` (the same session first fixed `main` on `fix/16-portal-rate-limit`, run 47999896570 green)
- **Delivered**: 2026-12-08 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Interim Convert**: removed entirely; activation from `ReadyForActivation` is the only path to an employee (recommended)
- **Newer H&S versions at activation**: Pending rows + one link email in the same transaction, over "nothing extra" (recommended)
- **Expired visa**: blocks activation with 409 `right_to_work_expired`, over warn-only (recommended)
- **Data moved to the employee**: profile + start date AND the payroll / right-to-work fields (IRD, tax code, KiwiSaver, bank, work rights, visa expiry), encrypted as on the candidate (against the recommendation: profile + start date only, payroll fields left on the candidate)
- **Slice 06 employee activation** (readiness checks, override, onboarding panel): removed completely, production has no `OnboardingInProgress` employees that matter (against the recommendation: keep the code and its integration tests for legacy employees)
- **Payroll fields on the employee**: read-only in this slice; editing is a later slice (recommended)
- **Repeat activation**: answers 200 with the existing employee and writes nothing, so a double-click does not show an error (recommended; the human asked whether repeats happen at all: only by accident)
- **Portal rate limit** (`fix/16-portal-rate-limit`): in-journey portal reads moved to the 120/min valid-link budget, over raising the limit only for E2E (recommended)
- **Blind spot (Main Session)**: the first design note listed only IRD and bank as encrypted on the employee; the candidate encrypts all seven fields and AC-17.3 said so. The auditor caught it (with the loosened test that let it pass); fixed before Gate 2.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `Employees/Employee.cs`, `EmployeeConfiguration.cs`, migration `Slice17EmployeePayroll` | Tax code, KiwiSaver status / rate, work-rights status and visa expiry stored as plain columns; AC-17.3 requires the candidate's encryption | fixed (all seven in `ProtectedFields`, migration regenerated with `text` columns) |
| must-fix | `IntegrationTests/FieldEncryptionBindingTests.cs` | Plain-column guard was extended to admit the five fields: a weakened assertion (AGENTS.md §6) | fixed (list restored to `main`) |
| should-fix | `employees/employee-payroll-card.tsx` | Expired visa not highlighted (AC-17.15a = AC-10.16 display) | fixed (`EmployeePayrollResponse.VisaExpired`, NZ day; contract re-frozen) |
| should-fix | `CandidateDuplicateEmailTests.cs` | AC-17.10 had no tagged test | fixed (tag + no-audit / status assertions) |
| should-fix | `Dashboard/ActivationQueue/ActivationQueueHandler.cs` | Candidates moved to `ReadyForActivation` by migration `OnboardingStateMachine` have no induction row; their `UpdatedAt` was shown as "Signed" | fixed (`InductionSignedAt` nullable, ordered by `COALESCE(signed_at, updated_at)`, test added) |
| nit | `Candidates/CandidateStatus.cs:7` | XML doc said activation arrives later (published in OpenAPI) | fixed |
| nit | several (`CandidateLocks.cs`, `ContractLocks.cs`, `DocumentResponse.cs`, `UpdateEmployee.cs`, `Candidate.cs`) | Stale "conversion" wording | fixed (except `Candidate.Activation.cs:28`, pinned by two tests) |
| nit | `e2e/activation.spec.ts` | AC-17.2 did not assert the H&S acknowledgement PDF | fixed |
| nit | `CandidateActivationTests.cs` (273 lines) | Over 250 lines | fixed (split into `CandidateActivationEdgeTests.cs`) |
| nit | `ActivateCandidateHandler.cs:69` | From-status hard-coded | fixed (`Employee.InitialLifecycleStatus`) |
| nit | `UnitTests/CandidateTransitionKit.cs:53` | Reflection sets `Draft` | not a defect (`Draft` is unreachable through methods; the `Active` shortcut is gone) |

## 3. Drift & Tech Debt Watch

- **Contract and email tests run on legacy employees**: about 50 tests use `NewLegacyEmployeeAsync` (`OnboardingInProgress`, no H&S rows), while every real employee is now `Active` with H&S rows. Code allows both statuses, so there is no divergence today. Revisit when contract or outbox rules start depending on the lifecycle status: move those tests to `NewActiveEmployeeAsync` or a theory over both.
- **Integration suite doubled**: 8.5 min → 16.6 min locally, because employees are made through the real flow (invite → portal → sign → induction → activate). Revisit if the gate gets near the 10-minute foreground limit in CI or locally becomes a burden: a cheaper kit path for tests that only need "an Active employee".
- **Future start date blocks fixing a wrong site assignment**: an activated employee carries the candidate's start date; assignments cannot start before it and cannot end in the future, so a wrong assignment before day one cannot be ended until the start date passes. Raised at Gate 2.
- **`EmployeeAuditAsync` cutoff**: the test kit treats rows after the candidate's `Activated` row as post-activation; a handler writing after it would be miscounted.
- **Expired-visa test without a failing run**: `CandidateActivationEdgeTests` visa flag test could not compile before the member existed.

## 4. Time & Token Usage

- **Agent time**: 2:45 = active 1 h 5 min + waiting on background work 1 h 40 min (one Main Session; includes the `fix/16-portal-rate-limit` fix of `main` and Gate 1 of this slice).

```text
Session 55bca362-7d8f-4a0f-823a-af0ff9ff0a80  2026-12-08 04:56Z → 2026-12-08 08:28Z (wall 3 h 32 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, fix/16-portal-rate-limit, feat/17-activation-queue
  Models: claude-opus-5-5
  Active 1 h 5 min | 91 requests | 80 tool calls | output 64,767 | fresh input 190,834 | cache read 13,413,279
  Wall split: active 1 h 5 min | waiting on the human 46 min 57 s | waiting on background work 1 h 40 min
  Time per tool: Bash 66× 50 min 59 s | AskUserQuestion 3× 17 min 28 s | SendMessage 4× 0 min 15 s | Agent 6× 0 min 1 s
      10 min 2 s  Bash: Run gates 1 and 2
      9 min 17 s  AskUserQuestion: (no description)
      8 min 58 s  Bash: Run backend gates 1 and 2
      8 min 52 s  Bash: Re-run backend gates 1 and 2
      8 min 44 s  Bash: Re-run backend gates 1 and 2
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | `fix/16-portal-rate-limit` (3 rounds) | ~6 min | 57,362 | 23 |
| `backend-dev` | sonnet | contract freeze + implementation (one agent, resumed) | 53 min 30 s | 435,098 | 131 |
| `frontend-dev` | sonnet | implementation | 16 min 8 s | 168,736 | 61 |
| `code-auditor` | sonnet | audit | 3 min 49 s | 125,690 | 32 |
| `backend-dev` | sonnet | audit fixes + re-freeze (fresh) | 9 min 32 s | 113,192 | 46 |
| `frontend-dev` | sonnet | audit fixes + E2E spec fixes (fresh, resumed once) | 2 min 34 s | 40,998 | 26 |

## 5. Diff Footprint

```text
Range: main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +1913 / −366 |
| tests | 90 | +1764 / −1941 |
| docs | 2 | +56 / −3 |
| production | 48 | +593 / −675 |

Hand-written production files: 48 (+593 / −675)
```
