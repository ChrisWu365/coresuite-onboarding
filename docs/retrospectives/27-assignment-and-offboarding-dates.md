# Slice 27 retrospective: Assignment and offboarding dates

- **Slice doc**: `docs/slices/27-assignment-and-offboarding-dates.md` (ACs AC-26.10–26.17, AC-27.1–27.2)
- **Branch(es)**: `feat/27-assignment-and-offboarding-dates`
- **Delivered**: 2026-12-15 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

The ACs and design were settled in slice 26's Gate 1a / 1b (2026-12-14, see `docs/retrospectives/26-rehire-and-person-identity.md` §1); this slice started at Phase 2 with no new questions.

- **Split from slice 26 at Gate 1b**: assignment and offboarding dates became their own slice; ACs kept their AC-26 IDs (recommended)
- **End date semantics**: the end date is the last day on site; an end of today keeps the assignment active through today (recommended)
- **Derived on read, no background job**: "active on day d" = `is_active AND (end_date IS NULL OR end_date >= d)`, one definition (`EmployeeSite.ActiveOn`); the next write that touches a lapsed row persists the close (recommended)
- **A scheduled end keeps blocking a new assignment at the same site** (`409 already_assigned`); the admin brings the end forward instead (recommended)
- **Offboarding date**: refused before a start date already reached; any date for a hire who has not started (recommended)
- **Contract unchanged**: no DTO changed shape; `EmployeeSiteResponse.IsActive` carries the derived value.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `Features/Employees/Offboarding/CompleteOffboarding.cs:50` | A lapsed open row went through `Close()`: a `SiteAssignmentEnded` audit row for an end nobody made, and the end date could move backwards; `SetSiteActive` already closed lapsed rows quietly | fixed (lapsed rows closed by `CloseIfLapsed`, no audit; new AC-26.11 integration test, seen failing first) |
| should-fix | `frontend/e2e/scheduled-assignment-end.spec.ts:12` | Expected date text built from a hand-written month table, while the page uses `Intl` `en-NZ` (CLDR may print "Sept") | fixed (same `Intl.DateTimeFormat` as the page) |
| nit | `frontend/src/features/hr/employees/offboarding.test.tsx:182` | Test title missing its AC tag | fixed (`AC-26.16`) |
| nit | `Employees/EmployeeSite.ActiveOn.cs:17` | `IsActiveOn` compiled the expression on every call | fixed (one two-parameter rule, compiled once; `ActiveOn(day)` derived from it) |
| nit | `DashboardSeed.cs:98`, `EmployeeIneligibleTests.cs:112` | "Today" taken as the UTC day where handlers use the NZ day | fixed (`EmployeeSiteKit.NzToday()`) |

## 3. Drift & Tech Debt Watch

- `EndAssignment` is the only handler that commits and then returns a failure (a lapsed row is closed, then `409 assignment_ended`), so the refusal does not roll back the persisted derived state. Revisit if a second handler needs the same pattern: then give it a named helper instead of a second copy.
- `ActiveOn(day)` inlines the day as a constant, so EF caches one query plan per day for the assignment queries. Harmless at this scale; revisit if query-plan cache growth shows up in metrics.
- `Slice27AssignmentDates` Down fails once an open row carries a scheduled end (same limit as `Slice26Rehire`).
- `LockOpenAssignmentsAtSiteAsync` is largely redundant behind the employee lock and the site share lock (auditor); kept as the design names it and because it is cheap and ordered by id. Revisit if lock ordering is ever reworked.
- `DashboardSeed.cs:60` still takes the UTC day for a default visa expiry (outside the finding, harmless with its offset).

## 4. Time & Token Usage

- **Agent time**: about 0:36 = active 16 min + background 20 min (one Main Session; Gate 2 approved without changes).

```text
Session 481e8aa3-bd9e-4ad6-8230-3e7e742bd5e8  2026-12-15 06:47Z → 2026-12-15 07:25Z (wall 37 min 50 s)
  Branches: main, feat/27-assignment-and-offboarding-dates
  Models: claude-opus-5-5
  Active 16 min 10 s | 23 requests | 18 tool calls | output 13,839 | fresh input 73,645 | cache read 1,785,658
  Wall split: active 16 min 10 s | waiting on the human 1 min 27 s | waiting on background work 20 min 13 s
  Time per tool: Bash 10× 14 min 0 s | SendMessage 2× 0 min 12 s | Agent 4× 0 min 0 s | ToolSearch 1× 0 min 0 s
      5 min 54 s  Bash: Gate 2: full backend test suite
      4 min 14 s  Bash: Gate 3: frontend lint, type-check, tests, build
      3 min 43 s  Bash: Gate 4: browser E2E against isolated stack
      0 min 12 s  SendMessage: (no description)
       0 min 3 s  Bash: Gate 1: zero-warning backend build
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | contract freeze | 2 min 39 s | 56,292 | 24 |
| `backend-dev` | sonnet | implementation (continued, cumulative) | 16 min 9 s | 183,275 | 87 |
| `frontend-dev` | sonnet | implementation | 2 min 22 s | 58,513 | 9 |
| `code-auditor` | sonnet | audit | 1 min 47 s | 90,752 | 13 |
| `backend-dev` | sonnet | audit fixes (fresh) | 2 min 32 s | 36,575 | 15 |
| `frontend-dev` | sonnet | audit fixes (continued, cumulative) | 0 min 45 s | 60,154 | 1 |

## 5. Diff Footprint

Measured on the uncommitted working tree against `main` (`node scripts/diff-size.mjs HEAD` with intent-to-add); re-run as `main...<branch>` after the commit.

```text
Range: HEAD

| Category | Files | Lines + / − |
|---|---|---|
| generated | 3 | +1655 / −1 |
| tests | 20 | +902 / −28 |
| docs | 1 | +1 / −1 |
| production | 19 | +166 / −46 |

Hand-written production files: 19 (+166 / −46)
```
