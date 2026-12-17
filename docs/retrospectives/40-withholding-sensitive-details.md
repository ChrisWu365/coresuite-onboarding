# Slice 40 retrospective: Withholding sensitive details

- **Slice doc**: `docs/slices/40-withholding-sensitive-details.md` (ACs AC-31.11-31.14, 31.18-31.20, 31.22-31.24, 31.26)
- **Branch(es)**: `feat/40-withholding-sensitive-details`
- **Delivered**: 2026-12-18 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Activating a candidate also needs `sensitive_data.read`** (AC-31.26, after the first audit): chosen over a neutral error message, because the refusal for an expired visa reveals a withheld value and a neutral text could still be guessed (recommended)
- The rest of the design was approved at the Gate 1b of slice 31 and held.
- Decided by the Main Session within the ACs, presented at Gate 2 and approved without changes:
  - Without full access the candidate's link is always emailed, also with `sendEmail: false`; otherwise nobody would have it.
  - An agreement needs `sensitive_data.read` and `pay.read` whoever owns the file. An H&S or template file attached to a person counts as personal.
  - "Pay rate changed." replaces every reason of an `Approved` history entry without `pay.read`, also one without an amount.
  - `PUT employees/{id}` got the required field `keepPersonalDetails` (contract changes after the freeze, for AC-31.19).
- **400 instead of 403 for an invalid withheld value** accepted: chosen over checking the permission before validation, which would add a special case to two endpoints; nothing leaks or changes (recommended)

## 2. Code Auditor Findings

Two audits: the whole slice (not passed), then the fixes (passed).

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `CandidatesController.Activate` | The 409 for an expired visa told a caller without `sensitive_data.read` that the visa had expired | fixed: AC-31.26 |
| must-fix | `UpdateEmployee.cs`, `employee-form-sheet.tsx` | A permission granted while the edit form was open erased date of birth and address on save | fixed: `keepPersonalDetails`, decided once when the form opens |
| should-fix | `Withholding*Tests.cs` | Tests could pass while a value leaked: no check by property name, no expected status per file, and the visa task and the responses of changes were not covered | fixed |
| should-fix | `WithholdingSafetyTests.cs` | The site assignments route was called without the worker's data and skipped the property check | fixed; seen failing with a planted `dateOfBirth` |
| should-fix | `RolesAccess.dc.html` | The blocked activation was only in code, not in the prototype | fixed: "Candidate to activate" in the generator |
| should-fix | frontend and `docs/rules/` | Duplicate code, outdated comments, a rule inserted in the wrong place | fixed |
| nit | `UpdateEmployee.cs` | A tab with the previous bundle could still erase the two values by leaving `keepPersonalDetails` out | fixed: the field is required |
| nit | `employee-form-sheet.test.tsx` | The refetch test did not prove that the new record had arrived | fixed; seen failing without the protection |
| nit | `UpdateEmployee`, `CreateCandidate` validators | An invalid withheld value is 400, not the 403 of AC-31.19 / 31.8, because validation runs first. Nothing leaks or changes | accepted by the human (Gate 2, 2026-12-18) |
| nit | `PermissionRestriction.cs` | The test-only filter answers a bare 403 | not a defect: `PermissionMatrixTests` covers the real body |
| nit | comments, names, a missing assertion, the permission table | | fixed |

## 3. Drift & Tech Debt Watch

- **An error can reveal a withheld value as well as a response can.** The safety test calls only GET routes, so refusals of changes were found by reading. Trigger: a new rule that refuses an action because of a personal, health or pay value.
- **No system role has partial access**, so the partial states are tested with a test-only header and have no E2E spec. Trigger: slice 35 (custom roles), which can test them with real roles.
- **A custom role with `employees.manage` and `contracts.manage` but no `pay.read`** could send an unsent contract to an email address of its own, and the contract states the pay rate. Trigger: slice 35.
- **Not test-first in Phase 3**: the backend code was written before its tests. The protections were checked afterwards by removing two of them; the activation and `keepPersonalDetails` fixes were test-first. Trigger: the next `backend-dev` brief must ask for the failing output.

## 4. Time & Token Usage

- **Agent time**: 3:02 up to Human Gate 2 = the Main Session's active time + waiting on background work.

```text
Session 78b36740-6b52-45c6-805c-216d82e28b2c  2026-12-17 10:43Z → 2026-12-17 18:50Z (wall 8 h 6 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/40-withholding-sensitive-details
  Models: claude-opus-5-5
  Active 10 min 36 s | 51 requests | 58 tool calls | output 46,397 | fresh input 318,313 | cache read 6,323,416
  Wall split: active 10 min 36 s | waiting on the human 5 h 2 min | waiting on background work 2 h 52 min
  Time per tool: Bash 46× 4 min 27 s | SendMessage 1× 0 min 14 s | Agent 9× 0 min 6 s | ToolSearch 1× 0 min 2 s
      0 min 49 s  Bash: Tighten the refetch test, prove it fails without the protection, restore and check
      0 min 33 s  Bash: Record the new criterion and look up related code
      0 min 20 s  Bash: Read permission middleware, document types, download and link regeneration
      0 min 18 s  Bash: Read contract, activity and outbox responses and every caller that builds a detail
      0 min 17 s  Bash: Map the frontend files the slice touches and prototype wording
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | Sonnet | contract freeze | 2:43 | 94,238 | 25 |
| same `backend-dev` | Sonnet | implementation (tokens and calls as reported at its end) | 35:36 | 298,125 | 102 |
| `frontend-dev` | Sonnet | implementation | 25:12 | 199,203 | 73 |
| `code-auditor` | Opus | audit of the slice | 6:18 | 242,084 | 30 |
| `backend-dev` (fresh) | Sonnet | fixes, first audit | 13:17 | 100,509 | 34 |
| `frontend-dev` (fresh) | Sonnet | fixes, first audit | 10:59 | 89,141 | 37 |
| `backend-dev` (fresh) | Sonnet | activation (AC-31.26) | 3:01 | 45,253 | 16 |
| `frontend-dev` (fresh) | Sonnet | activation (AC-31.26) | 7:20 | 39,677 | 8 |
| `code-auditor` (fresh) | Opus | audit of the fixes | 3:57 | 300,784 | 36 |
| `backend-dev` (fresh) | Sonnet | fixes, second audit | 20:52 | 95,254 | 42 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +246 / −29 |
| tests | 26 | +2064 / −14 |
| docs | 10 | +128 / −17 |
| production | 57 | +722 / −212 |

Hand-written production files: 57 (+722 / −212)
```
