# Slice 41 retrospective: Log of who viewed sensitive details

- **Slice doc**: `docs/slices/41-sensitive-details-view-log.md` (ACs AC-41.1–41.18)
- **Branch(es)**: `feat/41-sensitive-details-view-log`
- **Delivered**: 2026-12-18 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Full values only after "Show"**: each Show is a server request that writes an entry. Chosen over logging every page opening, which would record people who looked at nothing. Tax code and KiwiSaver are hidden too. (recommended)
- **Pay rate behind "Show"**: it leaves the candidate header and the approval history ("Pay rate changed." for everyone). Otherwise every opened candidate page would count as a view of the pay rate. (recommended)
- **Log readable by `Owner` only**, on the candidate and employee pages, with no separate report: new permission `sensitive_views.read`. (recommended)
- **Entries kept without a time limit** until the privacy review decides. (recommended)
- **A returned personal link counts as a view of all three groups**, and the dashboard's expired-visa task no longer states the date, so neither is a way to see details without an entry. (recommended)
- **Masking moved from the browser to the server** (C# `SensitiveMask`), because a value the browser only masks has already been sent. This replaces AC-28.7/28.8.
- **One slice, not split**: a split would ship either full values that are not logged, or a log nobody can read. (recommended)
- **Signer's browser details masked like the IP address**, full only behind Show and logged. (recommended)
- **Append-only by database rights alone**: `GrantAsync` revokes UPDATE, DELETE and TRUNCATE on `hr.sensitive_views` at every start. Chosen over adding a hash chain, because the owner account that could get around the rights is used only for migrations at start-up. (recommended)

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `frontend/src/features/hr/shared/mask.test.ts` (deleted) | The edge cases (short values, IPv6, `::1`/`unknown`, blank user agent, address without a comma) were not ported to the server helper `SensitiveMask.cs`. | fixed: `CoreSuite.UnitTests/SensitiveMaskTests.cs` ports every row; all passed first time, no change to the helper |
| should-fix | `employee-form-sheet.test.tsx` | 273 lines, over the 250-line limit. | fixed: AC-41.4 tests moved to `employee-form-sheet-load.test.tsx` |
| should-fix | `SensitiveViewRefusalTests.cs` | No test where another tenant's owner calls a Show endpoint with this tenant's id (AC-41.5). | fixed: theory over the 4 Show routes, 404 and no entry |
| should-fix | `SensitiveViewRefusalTests.cs` | The cannot-save test (AC-41.11) did not cover the health, pay-rate, H&S acknowledgement or personal-link paths. | fixed for health and pay rate. The H&S acknowledgement download is not covered: its handler has a different setup. The link paths save in the link's own transaction. |
| should-fix | AC-41.13 | No test was linked to the retention criterion. | fixed: trait on the append-only test (AC-41.12 keeps its own tests) |
| nit | line endings | CRLF in four touched files. | not a defect: `main` already held them with CRLF and `.gitattributes` normalises on commit; `TenantRoutes.cs` converted to LF |
| nit | `CandidatesController.cs`, `EmployeesController.cs` | Doc comments said "same transaction as the read". | fixed: "saved before the values are returned" (API comments only, types regenerated) |
| nit | `ShowEmployeePersonalDetails.cs`, `employee-schema.ts` | The employee handler wrote its entry inline instead of using the shared helper; `toDefaults` cast the employee to `Record<string, unknown>`. | fixed: shared `LogViewAsync`; typed with the generated types |
| nit | `candidate-induction-card.tsx` | Repeats the download-then-refresh-log step that `use-document-download.ts` has. | not a defect: the card uses its own endpoint |
| nit | `DatabaseRoleSetup.cs` | A very long XML doc line. | fixed: wrapped |

Found at gate 3, not by the audit: 17 frontend tests failed in the contract, H&S and assignment pages (15 in 4 files when run alone). Their hand-written fake APIs answered every unknown GET with an employee. The new log request got an employee instead of `{items, hasMore}`, so the page did not render. Fixed in the fake APIs, with no assertion changed.

## 3. Drift & Tech Debt Watch

- **The H&S acknowledgement download has no cannot-save test.** It uses the same `AddFileViewAsync` as the document download, which has one. Revisit if that download path changes.
- **Fake APIs in frontend tests that serve the employee page must answer the log request** (`sensitiveReply` in `src/test/sensitive.ts`). Any new page section that makes its own request breaks such fake APIs the same way. Revisit when a section is added to the candidate or employee page.
- **`TenantDataMigrationTests.Every_business_table_has_a_tenant_column…` reports 0 tables when run completely alone**; it passes in the suite. Not checked on `main`. Revisit if it fails in CI.
- **The integration suite took 11 min 34 s** locally, against about 5.5 min recorded in slice 17. Several slices have added tests since. Revisit if the CI time becomes a problem.
- **Signer IP when `sensitive_data.read` is missing** stays null as in slice 40, so that IP mask is shown only to members with personal access. The user agent is masked for everyone.
- **AC-41.13 (retention)** has no code; a purge or export belongs to the privacy review.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 2:44 up to Human Gate 2 = 29 min active + 2 h 15 min waiting on background work.

```text
Session 9d15698b-2f2f-43aa-9de2-747d58328dd1  2026-12-17 21:20Z → 2026-12-18 02:19Z (wall 4 h 58 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/41-sensitive-details-view-log
  Models: claude-opus-5-5
  Active 29 min 10 s | 58 requests | 71 tool calls | output 56,670 | fresh input 496,494 | cache read 7,066,538
  Wall split: active 29 min 10 s | waiting on the human 2 h 13 min | waiting on background work 2 h 15 min
  Time per tool: Bash 47× 20 min 32 s | mcp__claude-artifacts__get_artifact 1× 2 min 2 s | mcp__claude-artifacts__guide 1× 2 min 1 s | ToolSearch 2× 2 min 1 s | Edit 2× 0 min 30 s | SendMessage 4× 0 min 18 s | mcp__claude-artifacts__publish_files 1× 0 min 9 s | mcp__claude-artifacts__read_file 2× 0 min 2 s | Agent 4× 0 min 1 s | mcp__claude-artifacts__list_files 1× 0 min 1 s | Write 1× 0 min 0 s | Grep 1× 0 min 0 s | Read 2× 0 min 0 s | TaskStop 1× 0 min 0 s
      5 min 13 s  Bash: Gate 3 again: frontend lint, types, tests, build
       5 min 3 s  Bash: Gate 3: frontend lint, types, tests, build
      4 min 23 s  Bash: Gate 4: browser E2E against the real stack
       2 min 2 s  mcp__claude-artifacts__get_artifact: (no description)
       2 min 2 s  Bash: Find how prototypes are viewed, and link and document facts
```

The session ran on after this report (retrospective, Gate 2); the figures cover it up to here.

Tokens for a resumed agent are cumulative as the harness reports them; the "Δ tokens" column gives the run's own share.

| Sub-agent | Model | Run | Elapsed | Tokens | Δ tokens | Tool calls |
|---|---|---|---|---|---|---|
| `backend-dev` | Sonnet | contract freeze | 9:05 | 205,495 | 205,495 | 47 |
| same `backend-dev` | Sonnet | implementation | 34:50 | 348,933 | 143,438 | 102 |
| `frontend-dev` | Sonnet | implementation | 32:41 | 268,602 | 268,602 | 102 |
| `code-auditor` | Sonnet | audit of the slice | 5:15 | 192,142 | 192,142 | 28 |
| `backend-dev` (fresh) | Sonnet | audit fixes (first hand-back empty, resumed) | 2:00 + 2:27 | 55,543 | 55,543 | 9 + 10 |
| same `frontend-dev` | Sonnet | audit fixes | 2:28 | 273,641 | 5,039 | 3 |
| same `frontend-dev` | Sonnet | gate 3 test failures | 14:18 | 286,481 | 12,840 | 15 |

### Improvement

- **Rework share**: 8% = 73,422 / 883,099 (backend audit fixes 55,543 + frontend audit fixes 5,039 + gate 3 fix 12,840). Slices 37, 39 and 40 were 45%, 48% and 45%.
- **Largest avoidable cost**: the gate 3 failure. `frontend-dev` changed the shared test helpers (`src/test/*`) but ran only the spec files of the folders it changed. The 17 failures in other folders surfaced at gate 3. Cost: 12,840 sub-agent tokens, one extra 5-minute gate 3 run and the Main Session turns in between.
- **Result of the last change** (`backend-dev` reports the failing run before the implementation): **keep**. The report listed 38 of 45 new tests failing, with their messages. One audit round instead of two, and 1 must-fix against slice 40's two audit rounds. Rework share fell from 45% to 8%. The slices differ, so this is a hint, not proof.
- **One change for the next slice**: in `.claude/agents/frontend-dev.md` step 6, when a change touches a file under `src/test/`, the targeted vitest run includes every spec that imports that helper (`grep -rl` for its name), not only the changed folders. This adds checks and removes none.

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +4152 / −288 |
| tests | 67 | +1717 / −419 |
| docs | 19 | +716 / −171 |
| production | 63 | +1567 / −417 |

Hand-written production files: 63 (+1567 / −417)
```

The docs figure includes the process changes that were already uncommitted on `main` when the branch was made (AGENTS.md, rules reference, slices 32, 34, 38 and 42), which ship with this slice.
