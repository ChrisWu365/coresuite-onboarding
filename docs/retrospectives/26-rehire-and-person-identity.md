# Slice 26 retrospective: Rehire and one email per person

- **Slice doc**: `docs/slices/26-rehire-and-person-identity.md` (ACs AC-26.1–26.9, 26.18–26.20; AC-26.10–26.17 moved to slice 27)
- **Branch(es)**: `feat/26-rehire-and-person-identity`
- **Delivered**: 2026-12-14 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Origin**: the human found, while using the app, that an offboarded person could never be onboarded again and that "end date cannot be in the future" blocked planned assignment ends; asked whether both matched industry practice. Both were confirmed as gaps and became PRD §12.
- **Rehire model**: chose a new employee record per employment linked to the earlier one (`previous_employee_id`) over reactivating one record with employment periods, because `Inactive` stays final (AC-06.11), each employment keeps its own contracts, H&S and site history, and the rehire goes through the candidate flow that a new agreement and right-to-work check need anyway (recommended)
- **One email per person**: chose "an activated candidate no longer counts in duplicate-email checks" over copying a changed employee email back onto the candidate, because the candidate record is evidence of what was submitted and is never rewritten (recommended)
- **Gate 1a defaults**: returning people matched by email only; the rehire candidate form starts empty; an end date is the last day on site; a hire who has not started may be offboarded with an earlier date; a scheduled end keeps blocking a new assignment at the same site (all recommended)
- **Split at Gate 1b**: the 33-file design was split into slice 26 (rehire, email) and slice 27 (assignment and offboarding dates), ACs keeping their AC-26 IDs (recommended)
- **Gate 1b**: an end date of today keeps the assignment active through today (slice 27) (recommended)
- **Gate 2**: accepted the data-dependent Down migration as a known limit, and deferred the E2E status locator to one cross-spec cleanup; AC-26.20 accepted (all recommended)

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `backend/tests/CoreSuite.IntegrationTests/RehireTests.cs:202` | A test moved a `Rejected` candidate to `ReadyForActivation` by setting `Status` through reflection (red line: status only through the state machine) | fixed: both candidates reach the status through `MoveToAsync`; the shared email is written behind the handler's back as ciphertext. The test fails only when both the email lock and the unique-index catch are removed (each layer alone keeps the outcome) |
| must-fix | `Hr/PersonEmails.cs` (`FormerEmployeeIdAsync`) | The former-employee lookup (`lifecycle_status = 'Inactive'`) had no index once the email index became employed-only: a full scan on every candidate detail read and activation | fixed: `ix_employees_email_fingerprint_inactive`, plus a no-decryption lookup test |
| should-fix | `ActivateCandidateHandler.cs` | The new 409 `former_employee_rehired` was behaviour no AC named | fixed: AC-26.20 added (shown at Gate 2), test retagged |
| should-fix | `ActivateCandidateHandler.cs` | No catch on `ux_employees_email_fingerprint`: a row past the email lock gave 500 (pre-existing, now covered by AC-26.5) | fixed: catch by constraint name + constraint test |
| should-fix | `Hr/EmailFingerprintBackfill.cs:97` | The "employed holder" rule repeated in raw SQL, and that line had no test | fixed: `PersonEmails.EmployedWithFingerprint` used by both; backfill test with an ended row of the same address |
| should-fix | `RehireTests.cs` | 258 lines (limit 250); AC-26.2 asserted twice | fixed: audit-count assertion folded into the AC-26.2 theory (249 lines) |
| should-fix | slice docs 02, 03, 17 | Superseded ACs not marked in their own docs | fixed |
| should-fix | `Migrations/*_Slice26Rehire.cs` (Down) | Down recreates the old all-rows unique email index, so it fails once a rehire exists | accepted by the human (Gate 2, 2026-12-14): recorded in §3 |
| nit | `Hr/PersonEmails.cs` | `OrderByDescending(EndDate)` puts NULL end dates first in PostgreSQL | fixed |
| nit | `Hr/Employees/Employee.cs` | `ContinueEmployment` guard untested | fixed: `EmployeeRehireTests` |
| nit | `EmployeeResponses.cs`, `CandidateDetailQuery.cs` | Fully qualified `Expression`; a second round-trip for the fingerprint | fixed |
| nit | `frontend/src/features/hr/employees/employee-header.tsx` | Two copies of the link markup | fixed: local `EmployeeRecordLink` |
| nit | `frontend/e2e/rehire.spec.ts` | `h1 + span` CSS locator for the status (same pattern as ~10 existing specs) | deferred → a cross-spec cleanup (§3; human, Gate 2): `StatusBadge` has no accessible name, so no role locator exists without a component change |
| nit | 6 frontend files | CRLF in the working tree | fixed |

Gate 2 also caught `FieldEncryptionBindingTests` (the plain-text column list did not name `PreviousEmployeeId`, an id): fixed by listing it.

## 3. Drift & Tech Debt Watch

- **Down migration**: `Slice26Rehire` Down fails once any rehire exists (an `Inactive` and an employed row share a fingerprint). Nothing is lost; the rollback is refused. Revisit only if a rollback past slice 26 is ever needed: it would first need the rehire rows resolved.
- **Status locator in E2E specs**: `StatusBadge` renders a bare badge; specs read it with `h1 + span`. Revisit when a spec breaks on header markup: give the header status an accessible name and move every spec to a role locator in one cleanup.
- **Recognising a returning person by email only**: a person who returns with a new address becomes an unlinked new record. Revisit if admins report duplicates.
- **`UpdateProfile` edits `Inactive` employees' email**: this is what makes AC-26.20 reachable; a status guard there would remove the race entirely. Revisit if editing former employees is not needed.

## 4. Time & Token Usage

- **Agent time**: about 1:27 = active 47 min + background 39 min. The session also delivered `fix/18-log-noise` and `fix/18-dashboard-panels` before this slice, so the slice's share is roughly 1:00.

```text
Session 73643a25-7a8c-41e1-9610-f4cfec150939  2026-12-14 01:59Z → 2026-12-14 04:38Z (wall 2 h 39 min)
  First prompt: I have taken some screenshots of Grafana about observability metrics and loki log. is it good to put
  Branches: main, fix/18-log-noise, fix/18-dashboard-panels, feat/26-rehire-and-person-identity
  Models: claude-opus-5-5
  Active 47 min 33 s | 115 requests | 102 tool calls | output 77,596 | fresh input 238,108 | cache read 16,800,250
  Wall split: active 47 min 33 s | waiting on the human 1 h 12 min | waiting on background work 39 min 20 s
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `Explore` | inherited | code map for the design | 2 min 19 s | 90,295 | 19 |
| `backend-dev` | inherited | contract freeze | 2 min 50 s | 50,829 | 11 |
| `backend-dev` | inherited | implementation | 9 min 30 s | 134,584 | 36 |
| `frontend-dev` | inherited | implementation | 1 min 51 s | 50,042 | 9 |
| `code-auditor` | inherited | audit | 4 min 32 s | 152,557 | 33 |
| `backend-dev` | inherited | audit fixes | 5 min 14 s | 158,094 | 11 |
| `frontend-dev` | inherited | audit fixes | 1 min 4 s | 53,497 | 2 |
| `backend-dev` | inherited | gate 2 fix (plain-text list) | 0 min 43 s | 161,061 | 2 |

## 5. Diff Footprint

`node scripts/diff-size.mjs` (working tree incl. untracked vs main, before the commit; the untracked `docs/screenshots/observability/` PNGs are not part of the slice and are not counted as text lines):

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +1856 / −5 |
| tests | 14 | +739 / −4 |
| docs | 9 | +104 / −6 |
| production | 11 | +225 / −21 |

Hand-written production files: 11 (+225 / −21)
```
