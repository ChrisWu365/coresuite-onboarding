# Slice 03 retrospective: Employee profile & site assignments

- **Slice doc**: `docs/slices/03-employee-profile-and-sites.md` (ACs AC-03.1–03.29 reverse-engineered `AS IMPLEMENTED` and confirmed after delivery; AC-03.30–03.33 delivered later by the robustness cycle, see `00-platform-hardening.md`)
- **Branch(es)**: `feat/slice-03-cycle-1`, `feat/slice-03-cycle-2`, `feat/slice-03-cycle-3`, `feat/slice-03-cycle-4`, `feat/slice-03-cycle-5`; side branches in the same window: `feat/ci-speedup-1` (between cycles 2 and 3), `feat/acceptance-criteria-1` (after cycle 5)
- **Delivered**: 2026-12-04 (cycle 5 Human Gate 2 approved; plan archived as `docs/plans/2026-12-04-slice-03-employees.md` (removed in Process 6; in git history at `76cb8d1`))

Historical retrospective, written 2026-12-06 from the archived plan and the interaction logs of 2026-12-03 / 2026-12-04. Slice 03 predates per-cycle quality records, so audit findings are as itemised in the plan's "Notes from cycle N".

## 1. Human Steering & Architectural Decisions

- **Employee owns its profile** (Gate 1, all three defaults approved): the six candidate personal fields are copied to `Employee` at conversion, encrypted with their own AAD (`hr.employees.<column>|<id>`), **no backfill** for already converted employees; rejected: reading through to the linked candidate.
- **`EmployeeSite` without Stateless**: the spec defines a one-way `IsActive` flag, so an entity guard (`End` → `DomainException` → 409) plus two DB check constraints and the partial unique index `ux_employee_sites_active`; rejected: a state machine for a two-state flag.
- **Profile edits last-write-wins under a row lock** (no version token). Later revisited by the architecture review: `xmin` optimistic concurrency only from Slice 04 on; Slice 03 edits stay last-write-wins (GAP-03.5).
- **No PII in audit**: `ProfileUpdated` stores no values; assign / end store only the site name.
- **Employee uploads**: only `IdDocs`, `Qualifications`, `Other`; many per type, no delete. The store → save → delete-on-failure step was extracted to `Features/Documents/DocumentFileCommit.cs` instead of copied.
- **Models**: at Gate 1 the human asked for Sonnet (billing reasons); the plan locked Sonnet for all sub-agents, with `code-auditor` overridden to Sonnet at spawn time.
- **"Production-grade, not fast-but-bad"** (cycle 4 Gate 2): asked for "production-grade recommandation ... Plan first" on nits 2-7, which produced the `features/hr/assignments/` folder with pure form dialogs fed by `choices` props, one calendar-checked ISO date rule (`features/hr/shared/iso-date.ts`; `Date.parse` accepts `2026-02-30`) and explicit loading / error / empty states.
- **Rules instead of repeated nits**: the human asked "will this kind of problems appear again? should ... add rules", then approved a new §4 "Code Organisation & Shared Code" in `docs/rules/02-frontend-react.md` **and** ESLint with an import-boundary plugin (new cycle 5). The proposed Vitest architecture test was dropped as redundant.
- **Package approvals (cycle 5)**: `eslint`, `@eslint/js`, `typescript-eslint`, `eslint-plugin-boundaries`, `eslint-import-resolver-typescript`; the human added `eslint-plugin-react-hooks` themselves ("It's the standard companion. I approve this one.").
- **Boundary conflict, cycle 5** (82 lint errors, 33 of them boundaries): human chose **compose in routes** (assignments sections passed into the detail pages from route files via a render prop; list fetchers moved to `src/api/`) over a boundary exception, and **fix every typed-rule hit at the root** (no disables, no downgrades; `only-throw-error` `allow` for TanStack `Redirect` is a rule option).
- **Refactor timing**: `formatDate` move done ahead of Slice 04 because the dependency was concrete (about 12 importers) and growing; general rule given: refactor early when concrete, defer when speculative.
- **Mid-slice architecture review** (2026-12-04, all recommendations APPROVED): `docs/retrospectives/00-architecture-assessment.md` named Employees → site assignments the golden sample and set the robustness → gates → architecture → docs roadmap. Cycle 5 gained the `@/api/client`-only-in-`*-api.ts` rule and `--report-unused-disable-directives`.
- **Plan file versioned**: the human approved committing `.ai/current-plan.md` with each cycle's code commit (AGENTS.md §7 step 6).
- **AC-first rule** (after cycle 5): the human asked for Given-When-Then ACs before any code; slices 01-03 were reverse-engineered into ACs with gap lists, Medium gaps scheduled into the robustness cycle ("schedule medium gaps into robustness cycle and merge").
- **CI speed-up** (between cycles 2 and 3): the human asked whether to scan Sonar locally; decision: SonarCloud in CI stays authoritative, the IDE plugin is advisory; tests run once with coverage in the `sonar` job, NuGet / Sonar / Docker caches, docs-only pushes skipped (`feat/ci-speedup-1`).
- **E2E on the human's stack**: approved "Stop, test, restart" in cycle 3; in cycle 5 the permission classifier denied stopping the stack and the human approved Gate 2 with the CI `e2e` job as the E2E check.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `frontend/e2e/employees.spec.ts` | `rowA.getByText('Supervisor')` also matched "Site Supervisor" (strict-mode violation; documented E2E pitfall broken) | fixed (Main Session: `{ exact: true }`) |
| nit | `features/hr/candidates/use-candidate-action.ts` | Imported `EmployeeApiError`: two-way feature coupling (cycle 3) | fixed (shared `api/api-field-error.ts` `ApiFieldError` base) |
| nit | `employee-details-card.tsx:13` | `??` showed blank for `''` instead of "Not provided" | fixed |
| nit | employee edit sheet | Could be closed by overlay / Escape mid-request | fixed (close ignored while saving) |
| nit | candidate convert | Converting did not invalidate the employees list | fixed (conversion test seen failing without the fix) |
| nit | `startDate` validation | Lax `Date.parse` (cycles 3 and 4) | accepted by the human in cycle 3; fixed in cycle 4 (`iso-date.ts`) |
| nit | `assignment-form-support.ts`, sites ↔ employees | Cross-feature imports (dialogs, `errorMessage`, list fetchers) | fixed in cycle 4 fix round and cycle 5 (ESLint boundaries) |
| nit | assign dialog | No error text when the sites / employees choice query failed | fixed (loading / error + Retry / empty states, test per state) |
| nit | `EndAssignment` lock test, `employee_sites` constraints (cycle 2) | Missing end-assignment lock test; no raw-SQL constraint tests or test reaching the unique-violation catch | fixed (each lock test seen failing with its lock removed) |
| nit | `LoadError` (cycle 5) | Two class props instead of a `variant` | fixed (`variant: 'page' \| 'inline'`) |
| nit | candidate detail, `documents-api.ts`, `site-api-error.ts`, Retry tests (cycle 5) | Retry shown on a 404; generic download throws `CandidateApiError`; `SiteApiError` not an `ApiFieldError`; Retry tests wait 10 s for default retries | deferred → robustness cycle 2 (fixed there) |
| nit | `Update_waits_for_the_row_lock_of_the_employee` | Test does not discriminate (the handler's own `UPDATE` waits either way) | accepted by the human (cycle 1 Gate 2) as a known test limitation |

## 3. Drift & Tech Debt Watch

- **Last-write-wins profile / site edits** (GAP-03.5): revisit if concurrent admin editing is reported, or when `xmin` is extended to older forms.
- **Unpaginated employees list** (GAP-03.4, `ListEmployeesHandler.cs`): revisit when headcount makes the list slow.
- **Ended assignments cannot be corrected or reopened** (GAP-03.10): revisit if admins need to fix a wrong end date.
- **Low test gaps**: employee upload size / empty / name rules only tested at candidate level (GAP-03.8); E2E covers only the assignment journey (GAP-03.9).
- **Employee `StartDate` has no server rule** (GAP-03.6); `ProfileUpdated` names no fields (GAP-03.7, deliberate: no PII).
- **Lock tests on FK tables** must hold `FOR NO KEY UPDATE`: a plain `FOR UPDATE` blocks the FK key-share lock and passes without the handler lock.
- **Pre-existing, outside scope**: about 122 Prettier differences (not a gate; no drive-by reformatting); SonarCloud PR analysis fails until the project is rebound to this repository.

## 4. Time & Token Usage

Historical: aggregated from the "Agent usage log" of `docs/plans/2026-12-04-slice-03-employees.md` (removed in Process 6; in git history at `76cb8d1`) (Main Session rows backfilled with `scripts/session-usage.mjs`). Not in `docs/quality/README.md` (records start with the robustness plan).

| Cycle | Branch | Sub-agent tokens (runs) | Main active / wall | Prod files (lines + / −) |
|---|---|---|---|---|
| 1 | `feat/slice-03-cycle-1` | 400,264 (4) | 8 min 52 s / 4 h 14 min | not recorded |
| 2 | `feat/slice-03-cycle-2` | 301,698 (4) | 34 min 34 s / 1 h 19 min (incl. `feat/ci-speedup-1`) | not recorded |
| 3 | `feat/slice-03-cycle-3` | 306,404 (4) | 11 min 43 s / 35 min | not recorded |
| 4 | `feat/slice-03-cycle-4` | 466,147 (7) | 24 min 41 s / 10 h 6 min | not recorded |
| 5 | `feat/slice-03-cycle-5` | 341,261 (4) | 27 min 50 s / 1 h 42 min (incl. `feat/acceptance-criteria-1`) | not recorded |
| **Total** | | **1,815,774 (23 runs)** | **1 h 47 min 40 s / 17 h 56 min** | not recorded |

All sub-agents ran on Sonnet. Fix rounds that resumed a dev agent report tokens including re-read context (about 100k each in cycles 1-3).

## 5. Diff Footprint

Historical: not recorded. The archived plan holds no diff sizes and `scripts/diff-size.mjs` did not exist yet (added 2026-12-05). Test growth from the plan: backend 262 unit / 238 integration at slice start → 289 / 330 after cycle 2; frontend 186 Vitest → 298 after cycle 5; browser E2E 7 → 8 passing tests (new `employees.spec.ts`).
