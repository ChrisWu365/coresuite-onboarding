# Slice 56 retrospective: Expiry warnings

- **Slice doc**: `docs/slices/56-expiry-warnings.md` (ACs AC-56.1–56.22)
- **Branch(es)**: `feat/56-expiry-warnings`
- **Delivered**: not yet merged (draft pull request, 2026-12-29; autonomous mode, no human code review)

## 1. Human Steering & Architectural Decisions

- **Human**: approved the start of the build. No gate was approved by the human.
- **Decided by the agent**, all 15 decisions in the slice doc ("Gate decisions"). The ones with consequences:
  - 90 days' notice, on the dashboard and as a list filter, no email reminder.
  - An own endpoint and dialog for right to work, over making it part of the profile form: other permissions (`employees.manage` and `sensitive_data.read`).
  - A version check with `409`, over "the later save wins": changed after the gate review, because a stale page could remove a date its user never saw.
  - The 10-year limit also in the candidate portal: changed after the gate review, because activation copies the date from there.
  - A corrected date overwrites the old one; there is no history of visas.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `employee-detail-page.tsx`, `employee-payroll-card.tsx` | A message, an open form or shown details of one employee stayed on the page of another cached employee | fixed: page keyed by employee. The fix run found that the open profile form (older) could also save one person's data to another |
| should-fix | `right-to-work-dialog.tsx` | Hand-written field and error code; four copies of "which status is a visa" | fixed: shared field, select and `isVisaStatus` |
| should-fix | `EmployeeRightToWorkLockTests.cs` | Evidence that the lock tests fail without the lock was not recorded | fixed: recorded in `.ai/slices/56.md` |
| should-fix | `docs/human-notes.md:17` | Says that visa dates are read-only and not watched | open → coordinator: this session was not allowed to edit the file |
| nit | 7 | Order of usings, clock read twice, AC traits, a weak assertion, prototype differences | fixed |

The second audit passed.

## 3. Drift & Tech Debt Watch

- `Employee.Version` (`xmin`) is a concurrency token on every employee save. A new path that saves an employee without the row lock can end in a `500`. Trigger: any new employee writer.
- `docs/human-notes.md` needs the notes from `.ai/slices/56.md` and a correction of line 17. Trigger: this merge.
- The pages of a site, H&S document, contract template, email template and company are not keyed by their id, as the employee page was not. No failure was looked for or found there. Trigger: a direct link between two of the same kind.
- Dialogs opened by state do not return the focus on closing (older). Trigger: the next accessibility work.
- Overwritten visa dates cannot be recovered. Trigger: the first real client who needs a history of visas.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 1:33 = active 0:28 + waiting on background work 1:05, up to the commit of the audit fixes; pull request and CI not included.

```text
Session ce22e9e5-679a-47d4-9cf8-e020a95d547b  2026-12-29 03:42Z → 2026-12-29 05:15Z (wall 1 h 33 min)
  Branches: main, feat/56-expiry-warnings
  Models: claude-opus-5-6
  Active 27 min 37 s | 51 requests | 89 tool calls | output 64,509 | fresh input 477,296 | cache read 10,461,281
  Wall split: active 27 min 37 s | waiting on the human 0 min 0 s | waiting on background work 1 h 5 min
```

(First prompt and time per tool left out.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `web-fetch` | not reported | official New Zealand pages | 1:34 | 20,918 | 6 |
| `gate-reviewer` | opus | Gates 1a and 1b | 2:39 | 159,097 | 18 |
| `gate-reviewer` | opus | second round (resumed) | 0:49 | 188,428 | 3 |
| `backend-dev` | sonnet | contract freeze | 6:19 | 108,088 | 17 |
| `backend-dev` | sonnet | implementation (resumed) | 53:38 | 268,347 | 72 |
| `frontend-dev` | sonnet | implementation | 29:29 | 166,874 | 31 |
| `code-auditor` | opus | audit 1 | 4:50 | 254,523 | 31 |
| `frontend-dev` | sonnet | audit fixes (fresh) | 13:32 | 91,516 | 18 |
| `code-auditor` | opus | audit 2 (resumed) | 0:34 | 291,468 | 5 |

`git-committer` runs left out (19,000 to 29,000 tokens each). Backend nits were fixed by the Main Session.

### Improvement

- **Rework share**: 32 % = 382,984 / 1,180,816 sub-agent tokens, without `gate-reviewer` and `web-fetch` (slice 54: 60 %, slice 35: 27 %).
- **Largest avoidable cost**: the audit fix run and its audit (382,984 tokens). The main cause was state kept between two pages of the same kind, which neither the design nor the first tests looked at.
- **Result of the last change** (`frontend-dev` item 6, browser behaviour first): one more slice; 1 defect of this kind (browser Back between two employees), found in the audit. The hostile-file change proposed in slice 54 did not apply.
- **One change for the next slice**: proposed, not made: "a detail page is keyed by the id in its address, and a page with a form or shown personal details has a test that moves between two cached records". File: `docs/rules/02-frontend-react.md`. Judge it by audit findings of this kind.

## 5. Diff Footprint

Measured against `origin/main`, before this file was added.

```text
Range: origin/main...feat/56-expiry-warnings

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +2374 / −35 |
| tests | 40 | +1407 / −40 |
| docs | 23 | +467 / −22 |
| production | 45 | +787 / −118 |

Hand-written production files: 45 (+787 / −118)
```
