# Quality record: Slice 05 cycle 2a (`feat/hs-2a-assign-api`)

- **Date merged**: 2026-12-05
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-slice-05-hs.md`)
- **Scope**: backend only: `HsAcknowledgement` entity with a `Stateless` machine, table `hs_acknowledgements`, `POST /api/admin/hs-documents/{id}/assignments` (explicit ids or all eligible), retarget of earlier assignees inside a publish, pending / acknowledged counts on every H&S document response, `HsAssigned` audit. After a scale measurement asked for at Gate 2, both write paths use set-based inserts.
- **ACs**: AC-05.5, 05.6, 05.7, 05.8 (eligible part), 05.9, 05.10, 05.14, 05.18 (counts), 05.19 (assign 409).

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. Gate 1b, audit fixes, scale measurement and rewrite) | 24 min 23 s (1 h 27 min) | 40,664 / 112,042 / 6,030,289 | 45 |
| Sub | `backend-dev` | Sonnet | implementation | 16 min 30 s | 138,442 | 42 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 58 s | 61,630 | 7 |
| Sub | `code-auditor` | Sonnet | focused re-audit of the set-based rewrite | 40 s | 39,402 | 16 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| S1 | should-fix | `HsAssignConcurrencyTests.cs` / `HsAssignments.cs` (`RetargetAsync`) | publish-path employee share lock had a test but no mutation evidence | fixed (Main Session: share lock replaced by a plain read, `Publishing_waits_for_a_change_of_an_employee_it_retargets` failed, source restored) |
| S2 | should-fix | `PublishHsVersion.cs` | duplicate acknowledgement row on the publish path untested | fixed (Main Session: new test `A_new_version_row_written_behind_the_publishs_back_…` asserts 409, version unchanged, no stored file left, no extra audit row; removing the catch made it fail) |
| N1 | nit | `PublishHsVersion.cs` | missing blank line before `IsDuplicateVersion` | fixed (Main Session) |
| N2 | nit | `HsDocumentKit.cs` | unused helper `AckCountAsync` | fixed (Main Session: removed) |
| N3 | nit | `HsAssignments.cs`, `AssignHsDocument.cs` | "all" and holder reads are unbounded; the 500 cap applies only to explicit ids | not a defect: "all" must cover the whole workforce; the human questioned the cost at Gate 2, it was measured and the write paths made set-based (see below) |
| R1 | nit | `PublishHsVersion.cs` | `catch (Exception) when (...)` after the rewrite | fixed (Main Session: two typed catches) |
| R2 | nit | `HsAssignments.cs` | audit `OccurredAt` not normalised to UTC | fixed (Main Session: `now.ToUniversalTime()` once) |
| R3 | nit | `AuditLog.cs` | summary said audit rows always go through `SaveChanges` | fixed (Main Session: mentions the set-based insert) |

## Scale measurement (Gate 2, asked by the human)

Throwaway integration test (not committed), 5,000 / 20,000 eligible employees cloned by SQL, HTTP timings on the dev machine:

| Path | EF tracking (before) | Set-based (after) |
|---|---|---|
| assign-all | 2.5 s / 6.3 s | 0.55 s / 1.7 s |
| publish + retarget | 2.2 s / 6.3 s | 0.46 s / 2.1 s |
| repeat assign (nothing new) | 0.16 s / 0.29 s | 0.14 s / 0.32 s |

## Diff size

| Category | Files | Lines + / − |
|---|---|---|
| production | 15 | +448 / −15 |
| tests | 6 | +580 / −1 |
| generated | 5 | +1411 / −1 |
| docs | 4 | +37 / −5 (before the hand-over docs) |

Hand-written production files: 15 (over the limit of about 10). Gate 1b estimated about 10 after moving the employee endpoint to 2b; the response counts touched five existing handlers / queries with small edits (create, publish, set-active, queries, responses).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 27 min | 24 min 23 s | 45 min 11 s | 18 min 2 s |

Longest Main Session tool calls:
- 3 min 26 s: backend gates after the measurement rewrite
- 3 min 3 s: backend gates after the re-audit nits
- 3 min 1 s: backend gates after the first audit fixes

Speed-ups for the next cycle:
- Ask for scale-sensitive paths ("all employees" operations) to be measured in the dev run itself, at Gate 1b: this cycle re-ran the backend gates three times (about 6 min saved; same gates, run once on the final code).

## Changes to existing tests

- `HsDocumentAuthorizationTests.cs`: assign added to the 401 / 403 checks (no assertion removed).
- `HsDocumentKit.cs`: new helpers (assign, rows, acknowledge via the domain machine, audit); unused `AckCountAsync` removed.
- `frontend/src/features/hr/hs-documents/hs-document-fixtures.ts`: `pendingCount: 0`, `acknowledgedCount: 0` added for the new response fields.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 407 / 486 |
| Frontend lint, type-check, tests, build | 396 |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | success ([run 47495492811](https://github.com/ChrisWu365/human-resource-management/actions/runs/47495492811): backend, frontend, sonar, e2e, deploy) |

## Human decisions at the gates

- Gate 1b (2026-12-05): APPROVED all three recommendations: employee acknowledgements endpoint moved to cycle 2b; lock order document -> employee for assign and publish; an explicitly listed ineligible employee rejects the request with 409 `employee_not_eligible` (test in Slice 06).
- Gate 2 (2026-12-05): the human asked whether the 500 limit is production grade for "assign to all" and for large organisations; asked for the measurement, which led to the set-based rewrite. Then APPROVED, including the 15-file overrun.
