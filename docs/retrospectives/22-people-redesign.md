# Slice 22 retrospective: People redesign: employees and candidates

- **Slice doc**: `docs/slices/22-people-redesign.md` (ACs AC-22.1–22.21)
- **Branch(es)**: `feat/22-people-redesign`
- **Delivered**: 2026-12-13 (Human Gate 2 approved, no changes requested)

## 1. Human Steering & Architectural Decisions

- **Frontend only**: status counts computed in the browser from one unfiltered list per page; no API, schema or migration change, Phase 2 skipped, gates 1-2 skipped (no `backend/` change). The unused server-side filter parameters of `listEmployees` / `employeeListKey` were then removed (audit finding), with the one API-client test that covered only that parameter. (recommended)
- **Employee outstanding alert**: offers the existing "Copy a new link" H&S dialog (same `HsLinkPanel`, rendered in the alert and in the card) rather than a text-only alert; composed in the route from hooks the `hs-documents` and `contracts` features export, so the employees feature imports neither. (recommended)
- **Tab counts follow search and site filter**: chosen over counts of the whole list, so a tab's number always equals the rows it shows. (recommended)
- **"Review skipped"** step when a candidate was created without review first, chosen over ticking a review that never happened. (recommended)
- **Regenerate link in Contract signed**: the backend already allowed it; the page now offers it, closing the open item from 2026-12-13 (a signed candidate who lost the link could not reach the H&S induction). (recommended)
- **"Employee record" link** on an activated candidate, mirroring "Candidate record" on the employee. The existing "View employee" alert stays (AC-22.21). (recommended)
- **Prototype sync before code**: the three AC additions (Employee record link, Review skipped, "Copy a new link") were made in `docs/design/generator` and regenerated (new "Activated" State tweak on CandidateDetail). (recommended)
- **Site chips as a new `Chip`** (not `Badge`, which stays for statuses); candidate rows open through the name link only. Employee rows keep their existing row click. (recommended)
- **Status tab in the URL** (`?status=`), following rules 02 §4; the old pages kept it in component state.

## 2. Code Auditor Findings

No blocker or major finding; no architecture drift.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `frontend/src/api/employees-list-api.ts:10,14` | Server filter parameters no longer used (YAGNI) | fixed |
| nit | `frontend/src/components/ui/status-tabs.tsx:39` | Inconsistent formatting of the count span | fixed |
| should-fix | `frontend/src/features/hr/candidates/candidate-progress.tsx:21` | Fixed 7-column progress bar cramps on phones | fixed (4 columns below `sm`) |
| should-fix | `frontend/src/features/hr/employees/employee-details-card.tsx` | Employee Created / Updated fields no longer shown | not a defect: the approved prototype omits them; the history still records the changes |
| nit | `candidate-progress.tsx` | Done state only conveyed by "✓" | fixed (tick `aria-hidden`, `sr-only` "(done)") |
| nit | `frontend/src/features/hr/shared/history-list.tsx` | Toggle without `aria-controls` | fixed |
| nit | `employees-api.ts:7`, `employee-header.tsx:11` | Double blank lines | fixed |

The auditor also judged the reported test changes: client-side filter tests replacing server-filter tests, removed Email / Created column assertions, "Not provided" count 4 → at least 3, candidate row-click test replaced. Each one is justified by a confirmed AC or an approved design decision, so none is a weakening.

## 3. Drift & Tech Debt Watch

- History panels show the latest three events but keep the server's oldest-first order ("Show all" adds the older ones above); the prototype is newest-first. Revisit if HR finds it confusing: changing the order touches existing tests and `e2e/support/history.ts`.
- An employee with an outstanding H&S document shows two "Copy new link" panels (alert and card); tests and E2E scope them by region. If a third place needs it, lift the dialog state instead of rendering a third panel.
- `CandidateDetail` shows both the "View employee" alert and the header "Employee record" link; drop the alert when `e2e/activation.spec.ts` and its unit test move to the header link.
- `DetailsSubmitted` maps to the Review step (Agreement without review); it is transient inside the submit request, so it should never be seen.
- Edit profile reads "Start date (optional)" (the field is optional in the schema; the prototype has no marker).

## 4. Time & Token Usage

- **Agent time**: 0:28 = 12 min active + 16 min waiting on background work (one Main Session, also covering Gate 1a / 1b and two deploy questions from the human).

```text
Session 0e276410-7793-4196-9eb5-00bdecf2e995  2026-12-12 18:09Z → 2026-12-12 19:28Z (wall 1 h 19 min)
  First prompt: <ide_selection>The user selected the lines 51 to 51 from d:\1_Projects\github\human-resource-managem
  Branches: main, feat/22-people-redesign
  Models: claude-opus-5-5
  Active 12 min 18 s | 43 requests | 37 tool calls | output 35,582 | fresh input 137,619 | cache read 5,187,685
  Wall split: active 12 min 18 s | waiting on the human 50 min 39 s | waiting on background work 16 min 10 s
  Time per tool: Bash 31× 6 min 44 s | Read 2× 0 min 2 s | Agent 3× 0 min 0 s
      3 min 41 s  Bash: Run frontend gate 3: lint, types, tests, build
      2 min 41 s  Bash: Run gate 4 browser E2E on isolated stack
       0 min 6 s  Bash: Verify contract hash, scope and line endings
       0 min 2 s  Bash: Check pipeline and plan changes
       0 min 2 s  Read: d:\1_Projects\github\human-resource-management\.ai\current-plan.md
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `frontend-dev` | Sonnet | implementation | 29 min 25 s | 350,008 | 124 |
| `code-auditor` | Sonnet | audit | 1 min 39 s | 107,500 | 17 |
| `frontend-dev` | Sonnet | audit fixes (fresh context) | 5 min 51 s | 41,428 | 31 |

Gates: 1-2 skipped (no `backend/` change); gate 3 green (979 unit tests, main chunk 462 KB); gate 4 E2E green on the first run.

## 5. Diff Footprint

Measured on the uncommitted working tree against `main` (`node scripts/diff-size.mjs main`, new files included with `git add -N`), before this retrospective was written.

```text
Range: main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 33 | +1125 / −132 |
| docs | 6 | +69 / −26 |
| production | 42 | +1049 / −431 |

Hand-written production files: 42 (+1049 / −431)
```
