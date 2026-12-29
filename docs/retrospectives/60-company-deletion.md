# Slice 60 retrospective: Deleting a company that has left

- **Slice doc**: `docs/slices/60-customer-data-deletion.md` (ACs AC-60.1–60.24)
- **Branch(es)**: `feat/60-company-deletion`
- **Delivered**: draft pull request 2026-12-30 (autonomous mode; not merged, the coordinator asks the human)

Decisions and their reasons are in the slice doc ("Gate decisions"). This file holds only what a later slice should know.

## 1. Human Steering & Architectural Decisions

The human approved the start and set the goals and limits; every decision was the agent's (`docs/rules/06-gate-decisions.md` §0).

- **One slice**: a company that can be scheduled but never deleted would look finished. (agent)
- **Two narrow database functions** over a start-up step with the owner's rights: they check themselves that the company is due, and the application can write neither the time nor the status of a request. (agent)
- **A new status `Leaving`** that `Tenant.IsOpenOn` counts as closed, with a mark for the export endpoints, over a read-only company. (agent)
- **A request from a restored backup is put on hold** instead of getting 7 more days: the gate review rejected the first design, because a customer who had cancelled would have been deleted unless somebody read a line in a terminal. (agent, after the review)
- **The list outside the database acts only after `restore.sh`** (a marker the application cannot write): a wrong line in a file must not delete a living company. (agent, after the review)

## 2. Code Auditor Findings

Two gate review rounds before the code: 8 must-fix points and 9 missing cases, then 14 smaller ones. The heaviest: a cancelled request could have been revived and been due at once; rows written by an export at the moment of the deletion would have stayed for ever, hidden by row-level security; the note that keeps the platform right from being given twice would have been deleted with an account.

First audit: 1 must-fix, 6 should-fix, 8 nits. Second: passed, 5 nits.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `ScheduleTenantDeletionHandler.cs`, `DeletionReminder.cs` | The emails named the day before the deletion: a helper for "last day of access" was used for a moment within a day | fixed |
| should-fix | `deploy/restore.sh` | A company deleted while the backup was being loaded was lost from the list | fixed: the list is read again after the application stopped |
| should-fix | `RestoredDeletions.cs` | Two lines with one id kept the application from starting | fixed |
| should-fix | `TenantDeletionRunningTests.cs` | The test of the export that is cut off passed without the cut | fixed, seen failing |
| should-fix | `RevokeOwnerInvitation.cs` | Still worked for a leaving company | fixed |
| should-fix | `DeletionEmailTexts.cs` | Told members that all data was deleted before the files were | fixed |
| should-fix | `TenantDeletion*Tests.cs` | No test for the locked account and for two of the four statuses | fixed |
| nit | `ExportStart.cs` (Hr) | A real deadlock between the start of an export and the deletion, which the lock table did not name | fixed: answered as busy; the table names it |
| nit | `deploy/restore.sh` | The proof is lost if the application is stopped between the commit and the writing of its line | kept as a rest risk, see §3; not accepted by the human |
| nit | the other 11 | Comments, texts, duplicates, a tripwire that was too narrow, "Check again" for owners | fixed |

**Found by the wide local run, not by an audit**: `RowSecurityWriteTests` relied on a right that this slice takes away, and five table counts in three test classes were still 20. The second is the lesson of slice 51, used in time.

**Found by the first CI run**: all tests passed, E2E and the real restore cycle included (coverage of new code 93 %). SonarCloud failed on one finding, S3453: a class with only a private constructor, which EF Core alone uses; it takes its value through the constructor now. Copying the private constructor of older entities brings the finding back when nothing else in the class creates it.

**Seen failing without their protection**: `FOR KEY SHARE` for the export request and the two-factor reset, the second check of the accounts, the check of revoke, the cut of a running export, the tripwire for a new table and for a new file column. **Not seen failing**: the refusals of the database and the machine tests, which were written after the contract freeze had built them.

## 3. Drift & Tech Debt Watch

- **A new table, a column that names a stored file, or a new place that stores files** must be added to the deletion functions by a new migration; tests fail until it is.
- **A company with hundreds of accounts and a very long history was not measured**: the check of each account reads the history, and `subject_id` has no index. Revisit when a deletion takes more than a minute.
- **One process**: the finishing of a deletion and the list are protected by semaphores in memory. A second api process would need a row lock.
- **The very small gap in `restore.sh`** (table above): the company comes back on hold or open; nothing is deleted wrongly.
- **All emails go through a queue in memory**: a crash can lose the notice to former members for good.
- **The owner's side of a leaving company has no E2E test**: the stack sends no email, so a new company cannot get an owner there. Component and integration tests cover it.
- **The runbook (AC-60.23) has no test** for the part "get back a company that was deleted by mistake". CI's restore covers a listed company and one on hold.
- **The proof has no end date.** Question for the lawyer.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: see "active" plus "waiting on background work" below, up to the writing of this file.

```text

```

Figures as the harness reported them; a resumed run may count its earlier context again.

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | Opus | Gates 1a and 1b | 4:01 | 165,288 | 21 |
| `gate-reviewer` | Opus | second round (resumed) | 1:08 | 188,520 | 3 |
| `backend-dev` | Sonnet | contract freeze | 9:45 | 178,876 | 33 |
| `backend-dev` | Sonnet | API, guard, functions (resumed) | 47:47 | 322,879 | 48 |
| `frontend-dev` | Sonnet | implementation | 17:52 | 170,397 | 27 |
| `backend-dev` | Sonnet | worker, list, restore step (fresh) | 21:02 | 237,310 | 40 |
| `code-auditor` | Opus | audit | 5:31 | 288,953 | 33 |
| `backend-dev` | Sonnet | audit fixes (fresh) | 21:13 | 115,704 | 25 |
| `code-auditor` | Opus | second audit (resumed) | 1:09 | 351,000 | 6 |

### Improvement

- **Rework share**: 28 % = 466,704 / 1,665,119 sub-agent tokens, without `gate-reviewer` (slice 51: 65 %, slice 53: 44 %).
- **Largest avoidable cost**: none large. The backend was split into two runs with a fresh agent for the second, which kept both near their budget.
- **Result of the last change** (a lock test is handed over with the failure seen without its lock; proposed in slice 51, used here through the brief): keep. No lock test was found that passes without its lock (slice 51: two).
- **One change for the next slice**: proposed, not made: "a slice that takes a right from the application role, or adds a table, runs every test class that names `RowSecurity`, `Database` or `BackupRestore`". File: `.claude/agents/backend-dev.md`. Judge it by CI failures of this kind (slice 51: one run, this slice: found locally by the Main Session).

## 5. Diff Footprint

Measured before the first commit, working tree against `main`.

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 8 | +4494 / −12 |
| tests | 42 | +2498 / −53 |
| docs | 13 | +485 / −9 |
| production | 97 | +2479 / −145 |

Hand-written production files: 97 (+2479 / −145)
```
