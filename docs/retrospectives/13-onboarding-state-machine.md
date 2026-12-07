# Slice 13 retrospective: Onboarding state machine and contract generation

- **Slice doc**: `docs/slices/13-onboarding-state-machine-and-contract-generation.md` (ACs AC-13.1–13.23)
- **Branch(es)**: `feat/13-onboarding-state-machine`
- **Delivered**: 2026-12-08 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Request changes returns to `Invited`** (Gate 1a): chosen over PRD §7 decision 2's `PendingReview -> DetailsSubmitted`, because `DetailsSubmitted` is a pass-through state (submit moves on to `PendingReview` or `ContractReady` in the same transaction) and a status meaning both "submitted" and "editable" would be ambiguous.
- **No `Expired` candidate status** (Gate 1a): no rule defines when an onboarding expires; link expiry stays token-based with the Slice 11 self-service resend.
- **No recruiter email on `PendingReview`; the "agreement ready" email is sent after the commit** (Gate 1a): the dashboard queue is the notification, and an email failure never undoes an approval (the response carries the link to copy).
- **Delivered as one slice** (Gate 1a): a split would have left candidates resting in `DetailsSubmitted` with no way to generate an agreement.
- **Contracts get nullable `employee_id` + nullable `candidate_id`** with a check constraint (Gate 1b), over a separate candidate-agreement table: the existing contract state machine is reused and slice 14 signs the same row.
- **Interim conversion from `ContractReady` (AC-13.23)** — blind spot caught during implementation, decided by the human: the approved design allowed conversion only from `ReadyForActivation`, which nothing reaches until slices 16/17, so production could not create employees for four slices and six E2E specs failed. The human chose (option 1 of 3) to allow conversion from `ContractReady` (candidate -> `Active`, agreement moves to the employee as `Sent`, signed copy uploaded with the existing action). Lesson for planning: when a design narrows a guard on the only path that creates an entity, check what still reaches it.
- **Implementation refinements** (backend agent, within the design): Approve accepts `startDate` only for a legacy candidate without one; `NeedsReview` also routes migrated candidates without pay rate or start date to review; admin upload of an `EmploymentContracts` document is refused once an agreement exists (`agreement_document_locked`); the employee-route contract lock filters `employee_id IS NOT NULL`, so candidate agreements are unreachable through employee send / cancel / sign until conversion.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | tests | No test tagged AC-13.7 or AC-13.21; preview / reset of `AgreementReady` untested | fixed (tags added; `EmailTemplateAgreementReadyTests`) |
| should-fix | `Auditing/AuditLog.cs`, `DependencyInjection.cs` | Over 250 lines (261, 254) | fixed (`AuditActions.cs`, `DependencyInjection.Candidates.cs`) |
| should-fix | 7 backend / frontend test files | Crossed 250 lines in this diff | fixed (split by concern, no assertion changes) |
| should-fix | `PortalTestKit.cs:135`, `UnitTests/CandidateTransitionTests.cs:96` | Test kits set `ContractSigned` / `ReadyForActivation` / `Active` through the private `Status` setter (reflection), because no trigger reaches them yet; no production code does this | deferred → slices 14, 16, 17 (each replaces the reflection for its status with the real trigger; the human approved Gate 2 without accepting it as permanent) |
| nit | `CreateCandidate.cs` `CurrentMandatoryHsVersionIdsAsync` | H&S versions read without a lock, unlike the template | not a defect: any version current during the invite is a valid snapshot (PRD §7 decision 5); comment added |
| nit | `CandidateRowLockTests.Approving_waits…` | Mutation evidence not verifiable from the code | fixed: re-verified (the test fails with the handler lock replaced by `FindAsync`, passes restored) |
| nit | `Contracts/ContractLocks.cs:12` | Comment outside the XML summary | fixed |
| nit | `candidates-api.ts` | Hand-listed status filter would not fail on a new status | fixed (`Record<Exclude<CandidateStatus,'Draft'>, true>`) |
| must-fix | `ConvertCandidateHandler.cs` (found by the Main Session's E2E gate, not the auditor) | Candidate conversion row and agreement-move row shared one timestamp, so the activity feed's order depended on random v7 id bits (`dashboard.spec.ts` failed once) | fixed (conversion row one microsecond later; integration test asserts the order) |

Lock tests with mutation evidence (rule 03 §3): `LockContractTemplateForUseAsync` (test holds `FOR NO KEY UPDATE`), Approve's `LockCandidateByIdAsync`, `LockUnassignedContractsOfCandidateAsync` (test holds `FOR KEY SHARE`); each was seen failing with the handler's lock removed.

## 3. Drift & Tech Debt Watch

- **Reflection status setter in test kits** (see §2): slices 14, 16 and 17 add the triggers into `ContractSigned`, `ReadyForActivation` and `Active`; each replaces the reflection for its status with the real transition.
- **Interim conversion** (AC-13.23): slice 17 replaces Convert with "Activate Worker" and must decide what happens to candidates converted from `ContractReady` in the meantime (unsigned agreement on an employee, H&S through the employee link flow).
- **Migration `Down`** is best effort (deletes candidate-owned contracts, cannot restore `ChangesRequested`); revisit only if a rollback is ever needed.
- **Audit history keeps legacy names** (`Submitted`, `ChangesRequested`, `Approved`, `ReviewStarted`): the frontend label map must keep them as long as old rows exist.
- **Same-transaction audit rows of one entity are spaced one microsecond** (submit, agreement, conversion): any new handler writing several audit rows for one entity must do the same, or history order becomes random.
- **Production candidate counts were not checked** before the migration (open item from Slice 12); the mapping covers every old status, so it is safe for any mix.
- `CandidateOnboardingTests.cs` (291 lines) was already over the limit on `main`.

## 4. Time & Token Usage

```text
Session 0be4a053-32ce-44d3-8c96-dfbef47bb70d  2026-12-07 08:15Z → 2026-12-07 11:44Z (wall 3 h 28 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/13-onboarding-state-machine
  Models: claude-opus-5-5
  Active 38 min 22 s | 54 requests | 48 tool calls | output 45,056 | fresh input 268,913 | cache read 8,038,600
  Wall split: active 38 min 22 s | waiting on the human 29 min 50 s | waiting on background work 2 h 20 min
  Time per tool: Bash 35× 23 min 23 s | Agent 6× 0 min 6 s | Edit 2× 0 min 3 s | Grep 1× 0 min 0 s | Read 2× 0 min 0 s | SendMessage 1× 0 min 0 s
      7 min 23 s  Bash: Gate 2: backend test suite
      7 min 18 s  Bash: Re-run full backend test suite
      2 min 34 s  Bash: Gate 4: browser E2E against the real stack
      2 min 17 s  Bash: Re-run browser E2E gate, log to scratchpad
       2 min 3 s  Bash: Gate 3: frontend lint, type-check, tests, build
```

(The report was taken before the session ended; the Gate 2 hand-over adds a few minutes.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | implementation | 60 min 27 s | 477,601 | 167 |
| `frontend-dev` | sonnet | implementation | 31 min 35 s | 246,319 | 107 |
| `backend-dev` | sonnet | AC-13.23 interim conversion | 17 min 7 s | 98,578 | 29 |
| `frontend-dev` | sonnet | AC-13.23 + E2E fixes (resumed) | 7 min 40 s | 259,762 (cumulative) | 7 |
| `code-auditor` | sonnet | audit | 4 min 20 s | 103,257 | 24 |
| `backend-dev` | sonnet | audit fixes | 17 min 32 s | 104,223 | 44 |
| `frontend-dev` | sonnet | audit fixes | 5 min 11 s | 42,041 | 11 |

## 5. Diff Footprint

```text
Range: main (working tree, before the commit)

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +2472 / −242 |
| tests | 94 | +2861 / −925 |
| docs | 2 | +67 / −3 |
| production | 73 | +1793 / −531 |

Hand-written production files: 73 (+1793 / −531)
```
