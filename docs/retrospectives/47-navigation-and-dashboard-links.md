# Slice 47 retrospective: Navigation and dashboard links

- **Slice doc**: `docs/slices/47-navigation-and-dashboard-links.md` (ACs AC-47.1–47.26)
- **Branch(es)**: `feat/47-navigation-and-dashboard-links`
- **Delivered**: 2026-12-28 (Human Gate 2 approved, with the three changes)

## 1. Human Steering & Architectural Decisions

- **Product direction** (PRD §17): 10 to 200 workers per company, sold as an easy-to-use SaaS product with familiar patterns. Slices 50-58 were drafted from it. The human's request.
- **Gate policy on trial in slice 48** (`docs/rules/06-gate-decisions.md`, `gate-reviewer`): routine decisions of Gates 1a and 1b pass without the human; law, privacy, cost, scope, workarounds, Gate 2, merges and deploys do not. Chosen over an agent that decides every gate. (recommended)
- **Comparison with established products** comes with every prototype. (recommended)
- **The five default answers at Gate 1a**. (recommended)
- **AC-47.23 corrected at Gate 1b**: "Email link" does not cancel a waiting email, unlike "Copy new link"; the first text said both do. (recommended)
- **AC-47.26 added at Gate 1b**: a site is not deactivated when its number of assignments changed after the dialog showed it. (recommended)
- **Screens stay with the human during the trial**: a new or changed screen is never passed by the policy. Decided at Gate 2. (recommended)

## 2. Code Auditor Findings

One audit: no must-fix, 6 should-fix, 7 nits. The fixes had no second audit; the Main Session read the search and E2E changes.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `activation`, `dashboard` specs | The path depended on leftover data, and another test's candidate could be activated | fixed: the URL follows the task's count, and the heading is checked first |
| should-fix | `list-urls.test.tsx` | No row-click test for four lists | fixed |
| should-fix | `page-titles.test.tsx` | Only titles before the data loads were tested | fixed |
| should-fix | `member-view-people`, `deactivation` tests | One assertion could no longer fail; successful reactivation was untested | fixed |
| should-fix | slice doc | Replaced criteria of slices 01, 05, 12, 21 and 24 not listed | fixed |
| should-fix | `AGENTS.md` §3.2, §3.3, §4.1 | Contradict the slice 48 trial | fixed: the trial paragraph names the sentences it replaces, approved at Gate 2 |
| nit | `use-search-text.ts` | Text typed just before a reload was lost | fixed, checked in the browser by `navigation.spec.ts` |
| nit | `candidates-page.tsx` | Wrong empty message for a filter in a company without candidates | fixed |
| nit | tests, `02-frontend-react.md` | Missing portal-click case, leftover mounted app, AC-47.2 not named, new conventions not in the rules | fixed |
| nit | `docs/screenshots` | Show the old menu | deferred → open item in the plan |

## 3. Drift & Tech Debt Watch

- **Deploy backend and frontend together**: `candidatesToReview` became `candidatesNeedingYou`, and deactivating a site can send the expected count.
- **Reload while typing** is verified in Chromium only. Revisit if a Safari or Firefox user loses search text.
- **Tests first**: the frontend tests were written after the code. The fix run broke the behaviour behind the tests it added and saw each one fail; the other new frontend tests were never seen failing.
- **Live design canvas**: its other pages still show the old menu, and the boards Platform, PlatformRecovery and CompanyName are missing there. `docs/design/prototype/` is complete.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 2:06 = active 0:13 + waiting on background work 1:53 (one Main Session, measured before Gate 2).

```text
Session c7fc8af8-dd9c-4799-b648-ca167717d4f4  2026-12-28 05:03Z → 2026-12-28 07:34Z (wall 2 h 31 min)
  Branches: main, feat/47-navigation-and-dashboard-links
  Models: claude-opus-5-6
  Active 12 min 33 s | 57 requests | 88 tool calls | output 73,306 | fresh input 426,818 | cache read 10,701,889
  Wall split: active 12 min 33 s | waiting on the human 26 min 5 s | waiting on background work 1 h 53 min
```

(First prompt and time per tool left out.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | contract freeze | 2:56 | 67,986 | 12 |
| `backend-dev` | sonnet | implementation (resumed) | 13:30 | 155,302 | 29 |
| `frontend-dev` | sonnet | implementation | 23:21 | 316,263 | 49 |
| `code-auditor` | sonnet | audit | 3:28 | 225,438 | 35 |
| `frontend-dev` | sonnet | audit fixes (fresh) | 17:09 | 127,253 | 20 |

Gate 2 ran twice, about 25 minutes each. Gates 1, 3 and 4 passed on their first run.

### Improvement

- **Rework share**: 14 % = 127,253 / 892,242 sub-agent tokens (slice 46: 27 %).
- **Largest avoidable cost**: the second gate 2 run, 25 minutes. `TenantDashboardTests` got the badge's new name but kept the old expected value (only "Pending review"). Its old assertion failed in the full suite; the hand-over and the audit both missed it.
- **Result of the last change**: checking each `getByText` before hand-over: keep. Locator errors in the audit and at gate 4: 0 (slice 46: 4 lines in 3 specs).
- **One change for the next slice** (approved at Gate 2): when a rule behind an existing field changes, `backend-dev` searches the tests for that field, works out each expected value again from the new AC, and runs those classes before hand-over. File: `.claude/agents/backend-dev.md` item 6. Judge it by gate 2 failures caused by an outdated expectation (this slice: 1).

## 5. Diff Footprint

`node scripts/diff-size.mjs` (working tree against `main`, before this file was added; the untracked `backend/tests/TestResults`, which is not part of the slice, is counted under tests):

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +109 / −17 |
| tests | 44 | +2230 / −295 |
| docs | 61 | +839 / −183 |
| production | 71 | +972 / −500 |

Hand-written production files: 71 (+972 / −500)
```
