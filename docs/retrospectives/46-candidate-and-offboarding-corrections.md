# Slice 46 retrospective: Candidate and offboarding corrections

- **Slice doc**: `docs/slices/46-candidate-and-offboarding-corrections.md` (ACs AC-46.1–46.6, 46.13–46.35)
- **Branch(es)**: `feat/46-candidate-and-offboarding-corrections`
- **Delivered**: 2026-12-28 (Human Gate 2 approved, with the improvement change)

## 1. Human Steering & Architectural Decisions

- **Closing after signing is its own slice** (49, AC-46.7–46.12 moved with their IDs): this slice does not have to wait for the lawyer's check. The human's decision at Gate 1a, with all other defaults accepted.
- **The stored status `Rejected` is renamed to `Closed`**: chosen over keeping the old name behind a new label. Old history rows keep `Rejected`. (recommended)
- **An empty pay rate in a correction means "keep the current one"**: the detail response does not hold the rate (slice 41), so the form cannot show it. (recommended)
- **AC-46.34**, "The last day has passed" on the employee page as well as the dashboard, added at Gate 1b. (recommended)
- **AC-46.35**, changing an email needs `pay.read`, added by the Main Session at the audit, confirmed at Gate 2. (recommended)
- **The custom-roles risk in §3** is accepted by the human until roles become configurable. (recommended)

## 2. Code Auditor Findings

First audit: 1 must-fix, 8 should-fix, 7 nits. Second audit, of the fixes only: 2 must-fix (both E2E locators), 3 nits.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `ComplianceTasks.cs` | The "Last day has passed" task sent no date | fixed |
| must-fix | `corrections.spec.ts` | Expected no Upload button on a closed candidate, which the page does show | fixed |
| must-fix | `corrections`, `candidates`, `apply` specs | "Reason: ..." is both in the alert and in the history, so the locator matched twice | fixed: scoped to the alert |
| should-fix | `CorrectInvitation.cs` | A member without `pay.read` could change the email to their own and later read the rate in the agreement | fixed: AC-46.35 |
| should-fix | offboarding dialogs, `employee-history.tsx` | "Offboarding date" next to "Last day"; unclear cancel text; new history actions without a label | fixed |
| should-fix | `candidate-rules.ts` | Upload was removed for closed candidates without an AC (from the Main Session's brief) | fixed: earlier behaviour restored |
| should-fix | several tests | Reason-dialog cases lost in the rewrite; closed-portal routes and offboarding cases not covered | fixed; the portal test reads the routes from the application |
| nit | several | Refresh after an action, duplicated helper, outdated comments and contract text, `hr-domain.md`, missing `Down` test | fixed |
| nit | `correct-details-sheet.tsx` | The result is shown in the sheet, not in a dialog | not a defect: follows the sheet rule in `02-frontend-react.md` §3 |

## 3. Drift & Tech Debt Watch

- **Custom roles**: a member with `candidates.manage` but without all three sensitive permissions could invite a candidate at their own address, or correct the email of an untouched invitation to it, and so hold a link that later opens details they may not read. No role allows this today (only Owner and Admin hold `candidates.manage`, and both have all three). Revisit when roles become configurable.
- **Deploy backend and frontend together**: `reject` became `close`, and `emailSent` became `email`.
- **Employee history** still shows "Reason: <id>" for the H&S assignment and link rows, as before this slice. Revisit with the next change to that history.
- **`CandidatePortalController`'s** doc comment still says "a rejected application". Correct it with the next contract change.
- **`TenantDataMigrationTests.Every_business_table_has_a_tenant_column…`** fails in a small filtered run and passes in the full suite: it depends on test order, and did before this slice. Revisit when it blocks a targeted run.
- **Tests first**: the dashboard and employee history unit tests, and some integration tests (blank reason, authorization, migration), were never seen failing.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: see "Wall split": active plus waiting on background work (one Main Session, measured before Gate 2).

```text
Session c396a69e-f681-4d65-92c0-39a85439d658  2026-12-28 02:23Z → 2026-12-28 05:00Z (wall 2 h 36 min)
  Branches: main, feat/46-candidate-and-offboarding-corrections
  Models: claude-opus-5-6
  Active 18 min 34 s | 55 requests | 81 tool calls | output 67,438 | fresh input 421,896 | cache read 10,609,784
  Wall split: active 18 min 34 s | waiting on the human 43 min 54 s | waiting on background work 1 h 34 min
```

(First prompt and time per tool left out.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | contract freeze | 6:35 | 177,635 | 30 |
| `backend-dev` | sonnet | implementation (resumed) | 40:12 | 339,977 | 73 |
| `frontend-dev` | sonnet | implementation | 32:10 | 248,064 | 58 |
| `code-auditor` | sonnet | audit | 3:18 | 277,673 | 32 |
| `backend-dev` | sonnet | audit fixes (fresh) | 5:12 | 116,511 | 19 |
| `frontend-dev` | sonnet | audit fixes (fresh) | 7:57 | 99,812 | 14 |
| `code-auditor` | sonnet | audit of the fixes | 2:29 | 166,156 | 24 |

Gate 2 took 25 minutes, gate 4 about 5 minutes. All four gates passed on the first run.

### Improvement

- **Rework share**: 27 % = (116,511 + 99,812 + 166,156) / 1,425,828 sub-agent tokens (slice 45: 34 %).
- **Largest avoidable cost**: the second audit, 166,156 tokens. Part of it went on comparing E2E locators with the pages, where it found both of its must-fix errors.
- **Result of the last change**: a fresh agent for audit fixes: keep. The two fix runs used 116,511 and 99,812 tokens, against 212,564 for the one resumed run in slice 45. Must-fix findings in the first audit: 1, as in slice 45. The Sonar listing for Terraform or `PATH` code: one more slice, because this slice has none.
- **One change for the next slice** (approved at Gate 2): before hand-over, `frontend-dev` checks each `getByText` in its E2E specs against everything the page shows (alert, history, toast) and scopes it to its region when the text appears more than once. File: `.claude/agents/frontend-dev.md` item 3. Judge it by the locator errors found in the audit or at gate 4 (this slice: 4 lines in 3 specs).

## 5. Diff Footprint

`node scripts/diff-size.mjs` (working tree against `main`, before this file was added; the untracked `backend/tests/TestResults`, which is not part of the slice, is counted under tests):

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +3100 / −207 |
| tests | 90 | +3247 / −329 |
| docs | 11 | +511 / −14 |
| production | 76 | +1379 / −322 |

Hand-written production files: 76 (+1379 / −322)
```
