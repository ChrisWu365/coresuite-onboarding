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
`hr.employees`: `offboarding_date date NULL`, `end_date date NULL`, `offboarding_notes_ciphertext text NULL` (protected field `offboarding_notes`, `Employee.ProtectedFields` + `Ignore` in `EmployeeConfiguration`).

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
- **2a — CURRENT** — branch `feat/lifecycle-2a-offboarding`. Backend only (`backend-dev`), AC-06.6–06.12 and 06.18 for the two offboarding endpoints, following the "Approved design" above: `StartOffboarding(date, notes)` / `CompleteOffboarding` triggers in `Employee.Lifecycle.cs`; one migration (`offboarding_date`, `end_date`, `offboarding_notes_ciphertext` as protected field `offboarding_notes`); `POST /api/admin/employees/{id}/offboarding` and `/offboarding/complete`; completion ends active `EmployeeSite` rows (lock order employee → site → assignment, `SiteAssignmentEnded` audit per row); audits `OffboardingStarted` / `OffboardingCompleted` via a new `AddEmployeeTransition` helper; `EmployeeDetail` gains `offboardingDate`, `endDate`, `offboardingNotes`; `AssignSite` refuses `Inactive` with 409 (AC-06.10). Then the open items below marked "Slice 06" that need an ineligible status (tests only). Lock tests + mutation evidence for every new `Lock*Async`. If the production file count exceeds ~10, split at Gate 1 into 2a (endpoints + migration) and 2a' (`AssignSite` guard + open-item tests). Gates 1-3 (no user-facing flow: E2E not run).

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
- **2a** — Offboarding backend + migration (AC-06.6–06.12, 06.18) + `AssignSite` Inactive guard + open items marked "Slice 06" below that need an ineligible status.
- **2b** — Offboarding UI + `Inactive` filter. E2E.
- **3a** — Dashboard backend (AC-06.13–06.16, 06.18).
- **3b** — Dashboard UI (AC-06.13–06.17). E2E.

## Open items
- Slice 06 (cycle 3a audit F1 / F3): tests for an ineligible employee on `POST employees/{id}/hs-link` and `/hs-link/email` (409 `employee_not_eligible`) and in `EmailOutboxProcessor` (attempt fails with `employee_not_eligible`, no email, no link), including the sender's employee share lock held while the status flips.
- Slice 06: add the HTTP test of 409 `employee_not_eligible` for an explicitly listed ineligible employee (decision (c) of cycle 2a), and the exclusion tests of AC-05.8.
- Slice 06 (cycle 3e audit F1): extend `EmailOutboxCancelTests.A_refused_copy_cancels_nothing` with the 409 `employee_not_eligible` path (ineligible employee with a `Pending` job: copy -> 409, job still `Pending`, no `HsLinkEmailCancelled` row); not testable before Slice 06 adds an ineligible lifecycle status.
- Slice 06 (cycle 3b note): `403 locked` portal test (ineligible employee) on all three public H&S endpoints.
- Slice 06 (cycle 2a; `Stateless` and `Active` done in 1a): AC-04.3's HTTP test of the 409 `employee_not_eligible` path of `CreateContractHandler` (audit finding F5 of Slice 04 cycle 1).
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
- `dotnet ef` failing with a `ResolvePackageAssets` NullReferenceException: run `dotnet restore backend/CoreSuite.slnx --force` (Slice 05 cycle 1); if that is not enough, delete `backend/src/Modules/CoreSuite.Modules.Hr/obj/project.assets.json` and `project.nuget.cache` and run a plain `dotnet restore backend/CoreSuite.slnx` (cycle 2a).
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
- Analyzer measurement recipe: `dotnet build backend/CoreSuite.slnx --no-incremental -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true -p:TreatWarningsAsErrors=false`, then deduplicate `file(line,col): warning ID` (the console summary repeats every warning). Building with `GenerateDocumentationFile=true` rewrites `openapi.json`: restore it after a measurement.
- `scripts/e2e.mjs` starts `coresuite-e2e` with `SMTP_HOST=''`: the E2E stack never sends mail, queued link emails fail.
