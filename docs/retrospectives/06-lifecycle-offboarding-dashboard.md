# Slice 06 retrospective: Employee lifecycle, offboarding & admin dashboard

- **Slice doc**: `docs/slices/06-lifecycle-offboarding-dashboard.md` (ACs AC-06.1–06.18, CONFIRMED 2026-12-04)
- **Branch(es)**: `feat/lifecycle-1a-activation`, `feat/lifecycle-1b-activation-ui`, `feat/lifecycle-2a-offboarding`, `feat/lifecycle-2b-offboarding-ui`, `feat/lifecycle-3a-dashboard`, `feat/lifecycle-3b-dashboard-ui`
- **Delivered**: 2026-12-06 (Human Gate 2 of cycle 3b approved; plan archived as `docs/plans/2026-12-06-slice-06-lifecycle-offboarding-dashboard.md` (removed in Process 6; in git history at `76cb8d1`))

Historical retrospective, synthesized from the archived plan, the six quality records in `docs/quality/cycles/2026-12-06-feat-lifecycle-*.md` and entries 12-25 of `docs/interaction-log/2026-12-06.md`.

## 1. Human Steering & Architectural Decisions

- **AC decisions (Gate 1a, 2026-12-04)**: offboarding may also start from `OnboardingInProgress` ("a hire who withdraws before starting"); H&S compliance counts only each mandatory document's current version (carried over from Slice 05).
- **Gate 1b (2026-12-06)**: the human answered all three questions Yes ("APPROVED. I have freed some memory on the machine"):
  - **CsCheck approved** for the unit test project only (central package version, 5.0.2), for the AC-06.2 property test (≥ 1,000 cases).
  - **Offboarding notes encrypted at rest** as a protected field, over a plain `text` column; the audit row for `OffboardingStarted` stores only the ISO date, never the notes.
  - **Six cycles** (backend / UI pairs for activation, offboarding, dashboard) over one or two larger cycles, to stay near the ~10 production-file limit.
- **Lifecycle as a `Stateless` machine** in a new partial `Employee.Lifecycle.cs` (copy of the `Candidate` / `Contract` pattern), every unconfigured trigger throws 409 `employee_transition_refused` via `OnUnhandledTrigger`; chosen over status checks in handlers (AGENTS.md §6).
- **Readiness as a pure function** `ActivationReadiness.Evaluate(...)`, reused by the dashboard (3a), so the property test, the activation guard and the "Ready to activate" badge share one rule.
- **Concurrency by row locks**: every lifecycle change loads the employee `FOR UPDATE`; completion locks employee → sites (`FOR SHARE`, by id) → active assignments (`FOR UPDATE`, by id). Readiness is evaluated under the employee lock.
- **Design gaps left open on purpose** (no AC restricts them): completion may happen before `OffboardingDate`; `OffboardingInProgress` employees can still get a site (`AssignSite` refuses only `Inactive`).
- **Deviations approved at Gate 2**:
  - 1a: routes carry the `AdminControllerBase` prefix `/api/admin/...` (design said `/api/employees/...` and `/api/dashboard/...`); an override reason given when nothing is unmet succeeds with a null audit reason; only the `Activate` trigger configured in 1a.
  - 1b: the backend's 409s carry no `code`; the UI recognises "activation blocked" by the `missingItems` extension (`ActivationBlockedError` in `frontend/src/api/employee-api-error.ts`).
  - 2a: column named `offboarding_notes` (protected-field convention), not `offboarding_notes_ciphertext` as the plan said; 12 production files accepted without a split.
  - 3a: `OpenApiEnumNullStripper` in the Api project, and an unplanned `audit_logs` index migration.
  - 3b: sign-in now lands on `/` (dashboard) instead of `/sites`.
- **Conventions promoted at archive** (§7a) into `docs/rules/01`-`04`: 409 refetch handling, independent dashboard panels, test helpers in `frontend/src/test/`, empty-database tests (`DashboardKit.InEmptyDatabaseAsync`), CsCheck usage, the enum null stripper, `Active` eligibility (fixing `04-domain-rules.md` text "`Active` joins in Slice 06").

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `Features/Employees/ActivateEmployee/ActivateEmployee.cs:33` (1a F1) | Lock mutation evidence (`03-verification.md` §3) not visible. | fixed: lock replaced by a plain read, two lock tests failed, lock restored; evidence recorded. |
| should-fix | `Features/Employees/Offboarding/CompleteOffboarding.cs:33` (2a F1) | Unlocked read of site ids before the locks is race-free, but undocumented. | fixed: comment explains `AssignSite` takes the employee lock first and site deactivation only ends rows. |
| should-fix | `.ai/current-plan.md` (2a F2) | Plan named the column `offboarding_notes_ciphertext`. | fixed: plan corrected to `offboarding_notes`. |
| should-fix | `Sites/SiteLocks.cs` lock helpers (2a F3) | Mutation evidence missing for `LockSitesForUseAsync` / `LockActiveAssignmentsOfEmployeeAsync`. | fixed: each lock removed, its test failed, restored. |
| major | `complete-offboarding-dialog.tsx`, `start-offboarding-dialog.tsx`, `offboarding-actions.tsx` (2b M1) | After a 409 the dialog showed the error but did not refetch; page kept the stale status and still offered the refused action. | fixed: close dialog, invalidate `employeesQueryKey`, keep the message as `role="alert"` in the always-mounted `OffboardingActions`; became a rule in `02-frontend-react.md`. |
| minor | `offboarding.test.tsx` (2b m1) | No tests for 404, failures, pending / double submit. | fixed: per-dialog tests added. |
| minor | `employee-details-card.tsx:62` (2b m2) | Multi-line notes collapsed. | fixed: `whitespace-pre-wrap break-words`. |
| must-fix | `DashboardReviewQueueTests.cs`, `DashboardOnboardingTests.cs` (3a F1) | Empty-state tests set `Candidate.Status` / `Employee.LifecycleStatus` with `ExecuteUpdate` in a rolled-back transaction: AGENTS.md §6 red line. | fixed: `DashboardKit.InEmptyDatabaseAsync` (fresh migrated database, dropped afterwards); became a rule in `03-verification.md`. |
| should-fix | `backend/src/CoreSuite.Api/OpenApiLineEndings.cs` (3a F2) | Enum-null stripping placed in the line-endings class (SRP). | fixed: own class `OpenApiEnumNullStripper.cs`. |
| should-fix | `Features/Dashboard/Activity/RecentActivityHandler.cs` (3a F3) | Top-20 sort of append-only `audit_logs` without an index. | fixed: `ix_audit_logs_occurred_at (occurred_at DESC, id DESC)`, migration `AddAuditLogOccurredAtIndex`. |
| should-fix | `DashboardReviewQueueTests.cs` (3a F4) | Ordering test could not tell `SubmittedAt` from `Id` order (v7 ids). | fixed: submit order differs from creation order. |
| nit | `Features/Dashboard/Onboarding/OnboardingHandler.cs` (3a F6) | Four queries outside one transaction. | not a defect: read-only, next load is consistent; activation re-checks under the lock. |
| low | `activity-panel.tsx:19` (3b L3) | List key `occurredAt-entityId-action` can collide. | fixed (Main Session, which overrode the auditor's "unlikely"): offboarding completion writes several `SiteAssignmentEnded` rows in the same instant; key includes the position. |

Other nits (1a F2/F3, 1b N1-N3, 2a F4, 2b n1/n2, 3a F5, 3b L1/L2) were fixed or judged not defects; see the cycle records.

## 3. Drift & Tech Debt Watch

- **No clock abstraction**: handlers read `DateTimeOffset.UtcNow` directly (1a F3, not a defect). Revisit when a time-dependent rule needs deterministic tests.
- **Completion before `OffboardingDate`** is allowed and `OffboardingDate` has no range rule. Revisit if HR asks for scheduled offboarding.
- **`OffboardingInProgress` can still receive a site**. Revisit if a business rule forbids it.
- **Dashboard onboarding panel is not a consistent snapshot** (3a F6). Revisit if the dashboard drives any write.
- **E2E badge locator `h1 + span`** in `activation.spec.ts` / `offboarding.spec.ts` (accepted at Gate 2). Revisit if the employee header layout changes.
- **Landing-route changes**: the first 3b E2E run failed 12 specs on hard-coded `/sites` redirects (`routes/auth/callback.tsx`); a planning brief was added to the plan's open items.
- **Integration tests that assign H&S to everyone must call `factory.DrainOutboxAsync()`**, or `EmailOutboxWorkerTests` exceeds its 30 s limit.
- **`dotnet ef` restore breakage** recurred (2a, 3a); the per-project restore workaround is in the plan's environment facts, root cause not fixed.
- Known flaky test (`employee-form-sheet.test.tsx` Escape case, from Slice 04) still unfixed.

## 4. Time & Token Usage

Historical: aggregated from `docs/quality/README.md` rows and the agent tables of the six cycle records. Sub-agents ran on Sonnet, the Main Session on `claude-opus-5-5`. Wall time is the Main Session's, split into active / waiting on the human / waiting on background work.

| Cycle | Sub-agent runs | Sub-agent tokens | Main active | Wall (human / background) | Fix rounds |
|---|---|---|---|---|---|
| 1a | backend-dev 159,952; auditor 52,276 | 212,228 | 12 min 10 s | 1 h 8 min (20 min 8 s / 35 min 45 s) | 0 |
| 1b | frontend-dev 75,968; auditor 33,837 | 109,805 | 5 min 6 s | 29 min 24 s (7 min 54 s / 16 min 24 s) | 0 |
| 2a | backend-dev 172,075; auditor 62,456 | 234,531 | 8 min 10 s | 43 min 55 s (7 min 27 s / 28 min 18 s) | 0 |
| 2b | frontend-dev 58,467 + 72,266 (fix); auditor 32,936 | 163,669 | 4 min 17 s | 43 min 20 s (16 min 35 s / 22 min 28 s) | 1 |
| 3a | backend-dev 116,059 + 145,417 (fix); auditor 45,566 | 307,042 | 9 min 9 s | 1 h 1 min (11 min 16 s / 40 min 49 s) | 1 |
| 3b | frontend-dev 81,651; auditor 42,653 | 124,304 | 6 min 19 s | 41 min 38 s (15 min 51 s / 19 min 28 s) | 0 |
| **Total** | | **1,151,579** | **45 min 11 s** | **about 4 h 47 min** | **2** |

Speed-up lessons recorded: brief dev agents up front on the 409-refetch convention (2b) and on empty-database tests (3a, saves one ~10 min fix round).

## 5. Diff Footprint

Historical: aggregated from the "Diff size" tables of the cycle records (`scripts/diff-size.mjs` against `main`, before each commit). No single merge-range output exists for the slice.

| Cycle | Prod files (+ / −) | Test files (+ / −) | Generated (+ / −) | Tests after (unit / integration / frontend / E2E) | Pipeline |
|---|---|---|---|---|---|
| 1a | 12 (+239 / −9) | 9 (+608 / −3) | 2 (+290 / −5) | 435 / 590 / 461 / not run | success 47561235886 |
| 1b | 6 (+179 / −8) | 3 (+235 / −4) | 0 | 435 / 590 / 476 / 13 | success 47564399979 |
| 2a | 12 (+227 / −2) | 9 (+780 / −2) | 5 (+1596 / −0) | 435 / 622 / 476 / not run | success 47569838813 |
| 2b | 5 (+242 / −1) | 5 (+406 / −0) | 0 | 435 / 622 / 501 / 14 | success 47575738347 |
| 3a | 10 (+225 / −1) | 6 (+455 / −0) | 5 (+1799 / −7) | 435 / 645 / 501 / not run | success 47581871113 |
| 3b | 11 (+235 / −7) | 15 (+319 / −20) | 0 | 435 / 645 / 513 / 15 | success 47586352410 |
| **Total** | **56 (+1,347 / −28)** | **47 (+2,803 / −29)** | **12 (+3,685 / −12)** | | all green |

Three cycles exceeded the ~10 production-file limit (1a: 12, 2a: 12, 3b: 11); reasons in the records: CsCheck package files (1a), registration lines (2a, explicitly accepted "not split" at Gate 2), the OIDC callback found by E2E (3b).
