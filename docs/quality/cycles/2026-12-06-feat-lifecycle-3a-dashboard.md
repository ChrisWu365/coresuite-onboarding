# Quality record: Slice 06 cycle 3a (`feat/lifecycle-3a-dashboard`)

- **Date merged**: 2026-12-06
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...`)
- **Scope**: Dashboard backend: four admin read endpoints `GET /api/admin/dashboard/{review-queue,onboarding,site-headcount,activity}` (`Features/Dashboard/`), an OpenAPI schema transformer that keeps nullable enum properties from making the shared enum schema nullable, and an `audit_logs (occurred_at DESC, id DESC)` index (migration `AddAuditLogOccurredAtIndex`).
- **ACs**: AC-06.13–06.16, 06.18 (backend).

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. the 2b pipeline record) | 9 min 9 s (1 h 1 min wall, before the hand-over) | 12,794 / 66,372 / 1,979,457 | 20 |
| Sub | `backend-dev` | Sonnet | implementation (all three gates) | 30 min 8 s | 116,059 | 50 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 4 s | 45,566 | 10 |
| Sub | `backend-dev` (resumed) | Sonnet | audit fixes (all three gates) | 10 min 28 s | 145,417 | 27 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | must-fix | `DashboardReviewQueueTests.cs`, `DashboardOnboardingTests.cs` (empty states) | Tests set `Candidate.Status` / `Employee.LifecycleStatus` with `ExecuteUpdate` inside a rolled-back transaction: AGENTS.md §6 red line, no test exception. | fixed (backend-dev): `DashboardKit.InEmptyDatabaseAsync` runs the handler against a freshly migrated empty database on the same Testcontainers server and drops it; no status is mutated. |
| F2 | should-fix | `backend/src/CoreSuite.Api/OpenApiLineEndings.cs` | Enum-null stripping placed in the line-endings class (SRP / naming). | fixed (backend-dev): own class `OpenApiEnumNullStripper.cs`, registered next to it in `Program.cs`. |
| F3 | should-fix | `Features/Dashboard/Activity/RecentActivityHandler.cs` | Top-20 sort of the append-only `audit_logs` without an index: full scan per dashboard load. | fixed (backend-dev): index `ix_audit_logs_occurred_at (occurred_at DESC, id DESC)`, migration `AddAuditLogOccurredAtIndex`. |
| F4 | should-fix | `DashboardReviewQueueTests.cs` ordering test | Could not tell `ORDER BY SubmittedAt` from `ORDER BY Id` (v7 ids follow creation order). | fixed (backend-dev): candidates created A, B, C and submitted B, C, A; asserts [B, C, A]. |
| F5 | nit | `DashboardSiteHeadcountTests.cs` | Ordering check covers only one pair of sites. | not a defect: two sites with names at both ends of the alphabet already distinguish name order from id order. |
| F6 | nit | `Features/Dashboard/Onboarding/OnboardingHandler.cs` | Four queries run outside one transaction; a concurrent write can make one row slightly stale. | not a defect: read-only dashboard, each next load is consistent; activation itself re-checks readiness under the employee lock. |

No new `Lock*Async` calls (read-only handlers), so no lock tests or mutation evidence apply.

## Diff size

From `node scripts/diff-size.mjs HEAD` (working tree vs `main`, before the commit).

| Category | Files | Lines + / − |
|---|---|---|
| production | 10 | +225 / −1 |
| tests | 6 | +455 / −0 |
| generated | 5 | +1799 / −7 |
| docs | 3 | +2 / −3 |

Hand-written production files: 10 (within the limit of about 10).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 1 min | 9 min 9 s | 11 min 16 s | 40 min 49 s |

Longest Main Session tool calls:
- 4 min 33 s Gates 1-2: backend build and tests
- 1 min 34 s Gate 3: frontend gates
- 0 min 2 s recording the 2b pipeline result

Speed-ups for the next cycle:
- Brief the dev agent up front that empty-state tests use an isolated empty database (`DashboardKit.InEmptyDatabaseAsync`), never a status change: saves one audit-fix round (about 10 min) with the same tests.

## Changes to existing tests

None.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 435 / 645 |
| Frontend lint, type-check, tests, build | 501 |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | success (run 47581871113: backend, frontend, e2e, sonar, deploy all success) |

## Human decisions at the gates

- Gate 2 (2026-12-06): APPROVED, including the deviations: `OpenApiEnumNullStripper` in the Api project; the `audit_logs` index migration (the plan expected none).
