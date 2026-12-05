# Plan: Slice 06 — Employee lifecycle, offboarding & admin dashboard

Slice doc: `docs/slices/06-lifecycle-offboarding-dashboard.md` (ACs `CONFIRMED` 2026-12-04). Design APPROVED by the human 2026-12-06 (Human Gate 1b), with all three questions answered Yes: (1) CsCheck may be installed in the test project only (latest stable, central package version); (2) offboarding notes are encrypted at rest as a protected field; (3) six cycles as below. Durable conventions: `docs/rules/01`-`05`. Previous plan: `docs/plans/2026-12-06-slice-05-hs-acknowledgements.md` (record only).

## Approved design

### Domain
- `LifecycleStatus` gains `Active`, `OffboardingInProgress`, `Inactive` (stored by name, varchar(30): no migration for the values).
- `Employee` gets a `Stateless` machine (new partial file `Employee.Lifecycle.cs`, keep files < 250 lines; copy the `Candidate` / `Contract` pattern, `OnUnhandledTrigger` throws):
  - `OnboardingInProgress` --Activate--> `Active` (`PermitIf` guard: readiness met OR a valid override reason).
  - `OnboardingInProgress` | `Active` --StartOffboarding(date, notes)--> `OffboardingInProgress`.
  - `OffboardingInProgress` --CompleteOffboarding--> `Inactive` (final).
  - Any other trigger: `DomainException` Conflict `employee_transition_refused` (409) (AC-06.4, AC-06.11).
- `ActivationReadiness.Evaluate(contractStatuses, currentMandatoryAckStatuses)`: pure function returning the unmet items in a fixed order: `"No signed contract"` when no contract is `Signed`; `"H&S: n pending"` when n > 0 acknowledgements are `Pending`. Only rows whose H&S document is `IsMandatory && IsActive` and whose `DocumentVersion == CurrentVersion` are passed in (AC-06.5). The CsCheck property test (≥ 1,000 cases, AC-06.2) targets this function plus `Employee.Activate`. The dashboard (cycle 3a) reuses it.
- Override reason: null = no override; provided but blank/whitespace or > 500 chars = 400 (`override_reason_invalid`, field `overrideReason`) regardless of readiness. With unmet items and no override: 409 `activation_blocked` with ProblemDetails extension `missingItems: string[]` (via `Error.Extensions`), status unchanged.
- Eligibility: add `Active` to `Contract.StatusesAllowingNewContract` (AC-04.1) and `HsAcknowledgement.EligibleStatuses` (AC-05.6/05.8); frontend `ELIGIBLE_STATUSES` in `assign-hs-document-dialog.tsx` in cycle 1b. `AssignSite` refuses `Inactive` with 409 (AC-06.10, cycle 2a); `OffboardingInProgress` may still get a site (no AC forbids it).
- Concurrency: every lifecycle change loads the employee with `LockEmployeeByIdAsync` (FOR UPDATE) inside a transaction. Readiness is evaluated under that lock. Only a new `Pending` H&S row can make readiness worse, and its writers already take the employee FOR SHARE lock (serialized); `Signed` is a final contract status. Completing offboarding locks the employee, then the employee's active `EmployeeSite` rows FOR UPDATE ordered by id (lock order employee → site → assignment); AC-06.12 second completer sees `Inactive` → 409. Lock tests and mutation evidence per `03-verification.md` §3 for every new `Lock*Async`.
- Completion may happen before `OffboardingDate` (no AC restricts it). `OffboardingDate` is required, no range rule.

### Schema (cycle 2a, one migration)
`hr.employees`: `offboarding_date date NULL`, `end_date date NULL`, `offboarding_notes text NULL` holding the ciphertext (protected field `offboarding_notes`, `Employee.ProtectedFields` + `Ignore` in `EmployeeConfiguration`; columns are named after the field, `<column>_ciphertext` is only the shadow property).

### API (admin only; 401 / 403 tests, AC-06.18)
- `POST /api/employees/{id}/activate` body `{ overrideReason?: string }` → 200 `EmployeeDetail` | 400 | 404 | 409 (`activation_blocked` + `missingItems`, or `employee_transition_refused`).
- `POST /api/employees/{id}/offboarding` body `{ offboardingDate, notes? (≤ 2000) }` → 200 | 400 | 404 | 409.
- `POST /api/employees/{id}/offboarding/complete` → 200 | 404 | 409.
- `GET /api/dashboard/review-queue` → `{ count, items[{ id, fullName, status }] }` (Submitted / PendingReview) (AC-06.13).
- `GET /api/dashboard/onboarding` → `[{ id, fullName, latestContractStatus?, hsPendingCount, activeSiteCount, readyToActivate }]` (AC-06.14).
- `GET /api/dashboard/site-headcount` → active sites with the count of active assignments of `Active` employees, 0 included (AC-06.15).
- `GET /api/dashboard/activity` → latest 20 audit rows `{ occurredAt, actor, action, entityType, entityId }`, newest first; never the `reason` column (AC-06.16).
- `EmployeeDetail` gains `offboardingDate`, `endDate` (cycle 2a) and `offboardingNotes` (decrypted, admin only).

### Audit
- `EmployeeActivated`: from/to status; with an override, `reason` = `"Override: <reason> | Unmet: <items joined by '; '>"`.
- `OffboardingStarted`: from/to status, `reason` = the ISO date only (never the notes).
- `OffboardingCompleted`: from/to status; plus the existing `SiteAssignmentEnded` per ended assignment (detail = site name).
- New helper `AddEmployeeTransition(employee, action, fromStatus, actor, now, reason)`.

### Frontend
- Activate button tries a plain activation; on 409 `activation_blocked` a dialog lists `missingItems` and offers an override reason (1-500) and "Activate with override".
- Offboarding: start dialog (date, notes) and complete confirmation; `Inactive` filter on the employee list.
- `/` becomes the dashboard (replaces the redirect to `/sites`); four independent panels each with loading / error + Retry / empty (AC-06.17); times in Pacific/Auckland.

## Cycles
- ~~**1a**~~ (done, merged 2026-12-06; record `docs/quality/cycles/2026-12-06-feat-lifecycle-1a-activation.md`). Activation backend, CsCheck 5.0.2 (unit test project only).
- ~~**1b**~~ (done, merged 2026-12-06; record `docs/quality/cycles/2026-12-06-feat-lifecycle-1b-activation-ui.md`). Activation UI (`activate-employee.tsx`, `activation-override-dialog.tsx`), `Active` in the H&S assign dialog's `ELIGIBLE_STATUSES`, E2E `frontend/e2e/activation.spec.ts`.
- ~~**2a**~~ (done, merged 2026-12-06; record `docs/quality/cycles/2026-12-06-feat-lifecycle-2a-offboarding.md`). Offboarding backend, migration `AddEmployeeOffboarding`, `AssignSite` Inactive guard, the Slice 06 open-item tests.
- ~~**2b**~~ (done, merged 2026-12-06; record `docs/quality/cycles/2026-12-06-feat-lifecycle-2b-offboarding-ui.md`). Offboarding UI (`start-offboarding-dialog.tsx`, `complete-offboarding-dialog.tsx`, `offboarding-actions.tsx`), all four statuses in the list filter, E2E `frontend/e2e/offboarding.spec.ts`.
- ~~**3a**~~ (done, merged 2026-12-06; record `docs/quality/cycles/2026-12-06-feat-lifecycle-3a-dashboard.md`). Dashboard read endpoints `GET /api/admin/dashboard/{review-queue,onboarding,site-headcount,activity}`, `OpenApiEnumNullStripper`, migration `AddAuditLogOccurredAtIndex`.
- **3b — CURRENT** — branch `feat/lifecycle-3b-dashboard-ui`. Frontend only (`frontend-dev`), AC-06.13–06.17: `/` becomes the dashboard (replaces the redirect to `/sites`) with four independent panels (review queue with count and links to each candidate, "No candidates awaiting review." when empty; onboarding with badges `Contract: <latest status or None>`, `H&S: n Pending`, `Sites: n` and "Ready to activate"; site headcount incl. 0; activity: latest 20 with actor, action and time in Pacific/Auckland). Each panel has its own query, loading, error with Retry, and empty state; one failing panel must not blank the others (AC-06.17). Use the generated client only (types already in `schema.d.ts`, see cycle 3a outcome). E2E for the dashboard (all four gates). Last cycle of the plan: archive per AGENTS.md §7 steps 7/7a at its merge.

### Cycle 3a outcome (for later cycles)
- Endpoints (admin, `AdminControllerBase`): `review-queue` → `{ count, items[{ id, fullName, status }] }` (oldest submission first); `onboarding` → `[{ id, fullName, latestContractStatus (nullable ContractStatus), hsPendingCount, activeSiteCount, readyToActivate }]` (by name); `site-headcount` → `[{ siteId, siteName, headcount }]` (by name); `activity` → `[{ occurredAt, actor, action, entityType, entityId }]` (newest first, 20). Handlers in `Features/Dashboard/`.
- Empty-state integration tests in a shared database: use `DashboardKit.InEmptyDatabaseAsync` (fresh migrated database, dropped afterwards), never a direct status change (audit F1). Promote to `03-verification.md` at archive (§7a).
- A nullable enum property used to make the shared enum schema nullable; `backend/src/CoreSuite.Api/OpenApiEnumNullStripper.cs` strips `null` from enum schemas (the property itself stays nullable). Promote to `01-backend-dotnet.md` at archive.

### Cycle 2b outcome (for later cycles)
- UI convention (audit M1): a 409 on a lifecycle action means the status changed meanwhile, so close the dialog, invalidate `employeesQueryKey`, and keep the message as a `role="alert"` in a parent that stays mounted (`offboarding-actions.tsx`). 400 / 404 / other errors stay in the dialog. Promote to `02-frontend-react.md` at archive (§7a).
- Test-only helpers for a feature live in `frontend/src/test/` (the boundaries rule rejects them inside the feature folder), e.g. `src/test/offboarding.ts`.
- `lifecycleStatuses` in `employees-api.ts` lists all four statuses (drives the list filter pills).

### Cycle 2a outcome (for later cycles)
- Endpoints: `POST /api/admin/employees/{id}/offboarding` (body `{ offboardingDate, notes? }`) and `POST /api/admin/employees/{id}/offboarding/complete`; both return 200 `EmployeeDetail`. `EmployeeDetail` has `offboardingDate`, `endDate`, `offboardingNotes` (nullable).
- Handlers in `Features/Employees/Offboarding/`; locks `LockSitesForUseAsync` / `LockActiveAssignmentsOfEmployeeAsync` in `Sites/SiteLocks.cs`. Completion: employee FOR UPDATE → employee's sites FOR SHARE (by id) → active assignments FOR UPDATE (by id).
- `AddEmployeeTransition` already existed from 1a. `AssignSite` refuses only `Inactive` (`EmployeeInactive` error); `OffboardingInProgress` can still get a site.
- Test kit: `backend/tests/CoreSuite.IntegrationTests/EmployeeOffboardingKit.cs`; ineligible-status tests in `EmployeeIneligibleTests.cs`.

### Cycle 1b outcome (for later cycles)
- The backend's 409s carry no `code` field: a `ValidationProblem` with `errors.status` plus any extensions. The frontend recognises "activation blocked" by a `missingItems` array (`ActivationBlockedError` in `frontend/src/api/employee-api-error.ts`); other 409s show `errors.status` inline. Reuse this pattern for the offboarding UI (2b).
- `LifecycleStatusBadge` already knows all four statuses.

### Cycle 1a outcome (for later cycles)
- Endpoint routes carry the `AdminControllerBase` prefix: `/api/admin/employees/{id}/...` (the design's `/api/employees/...` paths and `/api/dashboard/...` become `/api/admin/...`).
- The state machine has only the `Activate` trigger (`Employee.Lifecycle.cs`); cycle 2a adds `StartOffboarding` / `CompleteOffboarding` and their `Configure` blocks. Every unconfigured trigger already throws 409 `employee_transition_refused` via `OnUnhandledTrigger`.
- An override reason given when nothing is unmet: success, audit `reason` null (approved at Gate 2). The override is validated by FluentValidation and again in `Employee.Activate` via the shared `Employee.IsValidOverrideReason`.
- Integration tests that assign H&S to all employees must call `factory.DrainOutboxAsync()` at the end: the queued link emails otherwise push `EmailOutboxWorkerTests.A_tick_that_fails_is_survived...` past its 30 s limit.
- Test kit for lifecycle tests: `backend/tests/CoreSuite.IntegrationTests/EmployeeActivationKit.cs`.
- `docs/rules/04-domain-rules.md` still says "`Active` joins in Slice 06": fix it at archive (§7a).

## Open items
- Known flaky (unrelated, not fixed): `employee-form-sheet.test.tsx` "ignores Escape and the overlay until the request has finished" failed once and passed on re-run (Slice 04 cycle 2).
- Auditor brief: ask `code-auditor` to check `03-verification.md` §3 lock-test coverage and mutation evidence for every new `Lock*Async` call (missed in Slice 04 cycle 3).

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done) → ~~robustness cycle~~ (done, `docs/plans/2026-12-04-robustness.md`) → ~~gates cycle~~ (done, `docs/plans/2026-12-04-gates.md`) → ~~architecture cycle~~ (done, `docs/plans/2026-12-04-architecture.md`) → ~~docs cycle~~ (done, `docs/plans/2026-12-05-docs.md`) → ~~Slice 04~~ (done, `docs/plans/2026-12-05-slice-04-contracts.md`) → ~~Slice 05~~ (done, `docs/plans/2026-12-06-slice-05-hs-acknowledgements.md`) → **Slice 06** (`docs/slices/06-lifecycle-offboarding-dashboard.md`). Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

## Environment facts

- Frontend gates: `npm run lint && npm run type-check && npm run test && npm run build` (lint is type-aware, ~25 s). Since gates cycle 1 (LF working trees) `npm run build` no longer leaves a line-ending diff in `src/routeTree.gen.ts`; a real diff there is now a CI failure.
- Boundary rule: `frontend/eslint.config.js` (`eslint-plugin-boundaries`); fix violations by moving code to `features/<module>/shared/` or `src/api/`, never by exceptions. Cross-feature composition happens in route files (render prop pattern, see `routes/employees/$employeeId.tsx`).
- Browser E2E recipe: `node scripts/e2e.mjs` from the repo root (stops the local stack only if it runs, isolated `coresuite-e2e` stack, health wait, Playwright with the `.env` admin account, always `down -v` and local restart; about 5 min with a warm Docker cache, run in the foreground with a 10-minute timeout). Standing permission: AGENTS.md §5 gate 4. If the harness kills it for low memory, run the steps it prints (`> ...` lines) as separate foreground calls. Pipeline watch: `node scripts/watch-run.mjs <run-id>` in the background.
- Console language is machine-specific: on the original dev machine `dotnet test` prints its summary in Chinese (`已通过!`, `失败`, `通过`); elsewhere it may be English (`Passed!`, `Failed!`). Check the first run's output and grep for what this machine prints.
- SonarCloud PR analysis still needs the project rebound to this repository (push-to-main analysis works).
- If the `sonar` job fails with HTTP 500s / `ce/submit` or CE-task `FAILED` errors (or `api/ce/task` says "Project doesn't exist"), suspect lost SonarCloud user permissions on the project first (happened 2026-12-04; the human re-granted them in the SonarCloud UI), not an outage.
- Main Session usage: before handing over at the end of a cycle, run `node scripts/session-usage.mjs <current session id prefix>` for the quality record's `Main | orchestrator` row (no `/cost` needed). When one session spans several cycles, subtract the previous cycle's figures.
- Data key rotation (none exists yet) must also recompute every `*_fingerprint` column: the backfill only fills NULLs (audit finding F4 of cycle 3b).
- E2E verifies the forwarded-headers trust behind Caddy (sign-in / sign-out need the forwarded scheme); run it whenever `ForwardedHeadersSetup`, `AuthSetup` or the Caddyfile changes.
- **IPv6 guard**: the site is IPv4 only (no AAAA record, Docker defaults, no `/etc/docker/daemon.json` on the VM). The compose network has no IPv6, so if an AAAA record is ever added, Docker's userland proxy would present every IPv6 visitor as the gateway address and they would share one rate-limit budget. Before adding an AAAA record, enable IPv6 on the compose network and repeat the PC + phone rate-limit test.
- `dotnet ef` failing with a `ResolvePackageAssets` NullReferenceException: run `dotnet restore backend/CoreSuite.slnx --force` (Slice 05 cycle 1); if that is not enough, delete `backend/src/Modules/CoreSuite.Modules.Hr/obj/project.assets.json` and `project.nuget.cache` and run a plain `dotnet restore backend/CoreSuite.slnx` (cycle 2a). If it still fails (cycle 3a): delete `obj/project.assets.json`, `obj/project.nuget.cache` and `obj/*.nuget.dgspec.json` in both `CoreSuite.Modules.Hr` and `CoreSuite.Api`, then `dotnet restore` each project separately (a solution-wide restore recreates the broken assets, so the per-project restore comes last). `dotnet ef migrations remove` needs a database; without one, delete the migration files by hand and rebuild.
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
- Analyzer measurement recipe: `dotnet build backend/CoreSuite.slnx --no-incremental -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true -p:TreatWarningsAsErrors=false`, then deduplicate `file(line,col): warning ID` (the console summary repeats every warning). Building with `GenerateDocumentationFile=true` rewrites `openapi.json`: restore it after a measurement.
- `scripts/e2e.mjs` starts `coresuite-e2e` with `SMTP_HOST=''`: the E2E stack never sends mail, queued link emails fail.
