# Approved Plan: Slice 03 (Employee Profile & Site Assignments)

Status: APPROVED by human on 2026-12-03 with all three Phase 1 defaults. Do not ask open questions; apply the decisions below.

Source spec: `docs/slices/03-employee-profile-and-sites.md`. Previous plans (read-only): `docs/plans/2026-12-03-slice-02-candidate-flow.md` (**read its "Notes from cycle 1-5" and "Environment facts" sections: they still apply**), `docs/plans/2026-12-03-slice-01-auth-sites-storage.md`.

## Review cycles

Work is delivered in five review cycles (cycle 5 added by the human 2026-12-04). **Implement ONLY the cycle marked CURRENT.**

1. Cycle 1 — Backend: employee profile fields, conversion copy, list / get / update, employee document upload  ✔ DONE (approved 2026-12-03, merged to `main`; see "Notes from cycle 1")
2. Cycle 2 — Backend: `EmployeeSite`, assign / end, site assignments endpoint, `siteId` filter + `activeSites`  ✔ DONE (approved 2026-12-03, merged to `main`; see "Notes from cycle 2")
3. Cycle 3 — Frontend: `/employees` list + `/employees/$employeeId` detail (profile edit, documents, history), candidate → employee link  ✔ DONE (approved 2026-12-03, merged to `main`; see "Notes from cycle 3")
4. Cycle 4 — Frontend: assignments on the employee page, new `/sites/$siteId` page, site filter, E2E  ✔ DONE (approved 2026-12-04 after the nit fix round, merged to `main`; see "Notes from cycle 4")
5. Cycle 5 — Tooling: ESLint + import-boundary plugin, `formatDate` move to `features/hr/shared/`, CI lint gate, `@/api/client` import rule, Retry gap on four pages (added by the human 2026-12-04)  ✔ DONE (approved 2026-12-04, merged to `main`; see "Cycle 5 progress and human decisions")

Branch per cycle: `feat/slice-03-cycle-<n>`. After Human Gate 2 approval: commit, merge to `main`, push, watch the pipeline. When cycle 5 is approved and merged, archive this file to `docs/plans/YYYY-MM-DD-slice-03-employees.md` with the final merge.

Every turn: append the human's prompt and a ≤3-sentence response summary to `docs/interaction-log/YYYY-MM-DD.md`; commit it with the next code commit. Every cycle: add a row per agent run to "Agent usage log".

**Models (human decision, 2026-12-03)**: Sonnet for sub-agents. `backend-dev` / `frontend-dev` already use `model: sonnet`; the Main Session passes `model: "sonnet"` when spawning `code-auditor` (its file still says opus; do not edit it).

## Fixed decisions (human, 2026-12-03)

- **No new packages.** All Slice 01-02 packages stay approved.
- **Employee owns its profile**: the six candidate personal fields (`dateOfBirth`, `phone`, `address`, `emergencyContactName`, `emergencyContactPhone`, `emergencyContactRelationship`) are added to `Employee`, encrypted at rest like the candidate's (AAD `hr.employees.<column>|<employee id>`), copied by conversion, editable by the admin. Plus one employment field `startDate` (`date`, nullable, plain). **No backfill**: employees converted before this slice keep those fields empty; the originals remain on the linked candidate.
- **Employee document upload**: allowed types `IdDocs`, `Qualifications`, `Other` only (contract types are for Slice 04, `HsDocs` for Slice 05, `CandidateDocs` for candidates). **Many documents per type** (no replacement), no delete. Same PDF rules as Slice 02 (`%PDF-` signature, ≤ 10 MB, encrypted file storage).
- **Site detail page** `/sites/$siteId` with assign and end (cycle 4).
- **`EmployeeSite` without Stateless**: the spec defines a one-way `IsActive` flag, not a status enum. Entity method `End(endDate)` with a guard (already ended → `DomainException` → 409) plus database check constraints.
- **End date**: must be ≥ start date; no "not in the future" check (would need NZ "today" on the server). Ending makes the assignment non-current immediately; `end_date` records the last day.
- **Profile edits are last-write-wins** (no version token, like Sites); the update runs under a row lock.
- Every profile update, employee document upload, assignment and end writes an `audit_logs` row (entity type `Employee`, actor = `currentUser.RequireUserId()`) in the same `SaveChanges`. `ProfileUpdated` stores **no values** (no PII in the log); `DocumentUploaded` stores the type code; `SiteAssigned` / `SiteAssignmentEnded` store the site name.
- `LifecycleStatus` stays `OnboardingInProgress` only (machine in Slice 06).

## Database schema (`hr` schema)

```text
employees (existing)                          -- cycle 1, migration AddEmployeeProfile (non-destructive)
  + date_of_birth, phone, address,
    emergency_contact_name, emergency_contact_phone,
    emergency_contact_relationship  text NULL  -- ciphertext (shadow properties, FieldEncryptionInterceptor)
  + start_date date NULL

employee_sites                                -- cycle 2, migration AddEmployeeSites, AuditableEntity
  id uuid PK (Guid.CreateVersion7)
  employee_id uuid FK -> employees (restrict)
  site_id     uuid FK -> sites (restrict)
  role_at_site varchar(100) NOT NULL           -- '' when none (same pattern as Site.Address)
  start_date date, end_date date NULL, is_active bool
  audit columns
  UNIQUE (employee_id, site_id) WHERE is_active  -- ux_employee_sites_active
  CHECK (is_active = (end_date IS NULL))
  CHECK (end_date IS NULL OR end_date >= start_date)
  index (site_id)
```

Plain-text length limits (validated before encryption) are the same as the candidate's: email 320, phone 50, address 500, emergency contact name 200 / phone 50 / relationship 100; full name and position title 200; role at site 100. Date of birth: in the past, not more than 120 years ago (same rule as candidate submit).

## API (`EmployeesController : AdminControllerBase`, route `api/admin/employees`)

| Cycle | Method | Route | Request | Response |
|---|---|---|---|---|
| 1 | GET | `/api/admin/employees?lifecycleStatus=` (cycle 2 adds `&siteId=`) | — | `200 EmployeeSummary[]`, newest first |
| 1 | GET | `/api/admin/employees/{id}` | — | `200 EmployeeDetail`; 404 |
| 1 | PUT | `/api/admin/employees/{id}` | `UpdateEmployeeRequest` | `200 EmployeeDetail`; 400; 404 |
| 1 | POST | `/api/admin/employees/{id}/documents` | multipart `file`, `documentTypeId` | `201 DocumentResponse`; 400; 404 |
| 2 | POST | `/api/admin/employees/{id}/sites` | `{ siteId, roleAtSite, startDate }` | `201 EmployeeSiteResponse`; 400; 404 (employee); 409 (unknown / inactive site, duplicate active) |
| 2 | POST | `/api/admin/employees/{id}/sites/{assignmentId}/end` | `{ endDate }` | `200 EmployeeSiteResponse`; 400 (before start); 404; 409 (already ended) |
| 2 | GET | `/api/admin/sites/{id}/assignments` | — | `200 SiteAssignmentResponse[]` (active first, then ended, each newest start first); 404 |

- `EmployeeSummary` = `{ id, fullName, email, positionTitle, lifecycleStatus, startDate, createdAt }`; cycle 2 adds `activeSites: [{ siteId, siteName }]`.
- `EmployeeDetail` = summary + `{ candidateId, dateOfBirth, phone, address, emergencyContactName, emergencyContactPhone, emergencyContactRelationship, updatedAt, documents: DocumentResponse[], history: [{ action, fromStatus, toStatus, reason, actor, occurredAt }] }` (history = employee audit rows, oldest first; documents = all rows with `employee_id = id`, including those handed over at conversion); cycle 2 adds `assignments: EmployeeSiteResponse[]`.
- `UpdateEmployeeRequest` = `fullName`, `email`, `positionTitle` (required) + `startDate`, `dateOfBirth`, `phone`, `address`, `emergencyContactName`, `emergencyContactPhone`, `emergencyContactRelationship` (optional; empty / null clears). Whole-object replace.
- `EmployeeSiteResponse` = `{ id, employeeId, siteId, siteName, roleAtSite, startDate, endDate, isActive }`; `SiteAssignmentResponse` = `{ id, employeeId, employeeName, positionTitle, roleAtSite, startDate, endDate, isActive }`.
- `?lifecycleStatus=` binds enum names only (`EnumNameModelBinder`). `siteId` filter = employees with an **active** assignment at that site.
- Concurrency: update and end lock the row (`SELECT … FOR UPDATE`, commit with `CancellationToken.None`). Assign reads the site with `FOR SHARE` (so a concurrent deactivation serialises) and relies on `ux_employee_sites_active` for a racing duplicate (catch the unique violation as in `SiteRules.cs` / `ConvertCandidateHandler`).

## Cycle 4 scope (DONE) — frontend only, plus browser E2E

Branch: `feat/slice-03-cycle-4`. Read "Fixed decisions", "API" (cycle 2 rows, `EmployeeSiteResponse` / `SiteAssignmentResponse`, `activeSites`, `assignments`), **"Notes from cycle 2"** (error contract: 404 / 409 under `errors.status[0]` / 400 field keys; ordering; `roleAtSite` is `''` when none), **"Notes from cycle 3"** (structure, shared components, query keys, E2E environment), `docs/rules/02-frontend-react.md`, and the Slice 02 archive's "E2E pitfalls". No backend change expected; if the UI needs one, stop and report it. Simple, never quick-and-dirty.

### frontend-dev
About 15-20 files: split into two delegations, each ending with green gates.

**(a) Employee page assignments + list site filter**
- Employee detail: an "Site assignments" section listing `assignments` (site name linking to `/sites/$siteId`, role at site — `''` shows "Not provided" or a dash, start date, end date, active / ended badge), active first as the API returns it.
- Assign: a form (dialog or sheet) with an active-site select (from the existing sites API, active only), role at site (optional, ≤ 100), start date (required). Server errors: `errors.status[0]` (409) as a form-level message, `errors.siteId[0]` / `errors.roleAtSite[0]` / `errors.startDate[0]` on fields. Pending state blocks closing (as the edit sheet does).
- End: per active row, a dialog with end date (required, ≥ start date client-side), `errors.endDate[0]` / `errors.status[0]` shown. On success of assign / end invalidate `employeesQueryKey` and the site assignments key.
- Employees list: show `activeSites` (site names) as a column; add a site filter (active sites select) sent to the server as `?siteId=`, combinable with the lifecycle status filter.
- Tests: assign happy path, validation, 409 message, end happy path, end before start, list `siteId` filter request, `activeSites` rendering.

**(b) Site detail page + E2E**
- Convert `routes/sites.tsx` into `routes/sites/index.tsx` + `routes/sites/$siteId.tsx` (as candidates / employees); sites table row → `/sites/$siteId`. Keep existing sites tests passing (move them with the route, do not weaken assertions).
- `/sites/$siteId`: site summary (name, address, active), edit through the existing `site-form-sheet.tsx`, the assignments list from `GET /api/admin/sites/{id}/assignments` (employee name linking to `/employees/$employeeId`, position, role at site, start / end, active / ended), assign an employee (employee select from the employees list; reuse the (a) assign form with the site fixed and the employee chosen) and end an active assignment (reuse the (a) end dialog). 404 → "Site not found". An inactive site shows no assign action (server would 409).
- Playwright `e2e/employees.spec.ts`: create two sites, take a candidate to an employee via the API / existing helpers (unique names, DB never reset), open the employee, edit the profile, upload a PDF, assign to both sites, filter the employee list by each site, end one assignment, check both site pages (one active, one ended) and the history. Follow the E2E pitfalls (`{ exact: true }` labels, dialog names = titles).
- Tests (Vitest): site detail states, assignments list, assign from the site page, end from the site page, route move.
- Gates: `cd frontend && npm run type-check && npm run test && npm run build`. New-code coverage ≥ 80%.

### Main session
- `code-auditor` (model sonnet, reads only), re-run the frontend gates once, browser E2E on the isolated stack (stop the human's local stack first and restart it after, wait for `/api/health`; see "Notes from cycle 3"), Human Gate 2. After approval and merge: mark cycle 5 CURRENT (archive only after cycle 5).

### Cycle 4 fix round (human APPROVED 2026-12-04: production-grade fixes for audit nits 2-7)

Delegation 1 (structure, nits 2, 3, 6):
- New feature folder `features/hr/assignments/`: move (`git mv`, assertions kept) `assignments-api.ts`, `assignment-form-support.ts`, `assign-site-dialog.tsx`, `end-assignment-dialog.tsx` and their tests from `employees/`. It depends only on `src/api/` and `features/hr/shared/`, never on `employees/` or `sites/`.
- The assign dialog becomes a pure form: the calling page passes `choices` (options + loading / error / retry state). Employee page passes active sites; site page passes employees. No `useQuery` for sites / employees inside `assignments/`.
- `errorMessage` moves from `candidates/use-candidate-action.ts` to `api/api-field-error.ts`; all importers updated.
- Nit 3: the assign dialog shows loading (select + submit disabled), load error (`role="alert"` + Retry, submit disabled) and empty ("No active sites. Create or reactivate a site first." / "No employees yet.", submit disabled); a test per state.
- Nit 6: `assignments/assignment-status-badge.tsx` (Active / Ended) and a shared empty-cell dash used by `employee-assignments.tsx` and `site-assignments.tsx`.
- After this, `sites/` and `employees/` import nothing from each other except `sites/sites-api` (list fetch) / `employees/employees-api` and `sites/format-date-time` (the latter moves in cycle 5).

Delegation 2 (nits 4, 5, 7):
- `features/hr/shared/iso-date.ts`: one Zod rule for date-only input: exact `YYYY-MM-DD` plus a real calendar date (UTC round-trip compare). `Date.parse` accepts `2026-02-30` and `2026-2-3` (verified with node). Used by assign, end, `employee-schema.ts` and `portal-schema.ts`; no `Date.parse` remains for date-only input. Unit tests: 30 Feb, 29 Feb leap / non-leap, unpadded, non-date, year boundary.
- Nit 5 tests: end dialog ignores Escape while saving; employee page shows "Ended" and no End button after ending (refreshed detail); `/sites`, `/sites/`, `/sites/<id>` render the right page.
- Nit 7: empty-state title / hint from a lookup keyed by filter kind (`site`, `status`, none) in `employees-page.tsx`.

Main Session: rules section 4 "Code organisation" in `docs/rules/02-frontend-react.md` (written by the Main Session); re-audit, gates, E2E, Human Gate 2. The Vitest architecture test proposed earlier is dropped: ESLint boundaries (cycle 5) enforce the same rule.

## Cycle 5 scope (DONE) — ESLint with an import-boundary plugin

Branch `feat/slice-03-cycle-5`. Human approved introducing ESLint with an import-boundary plugin (2026-12-04). Approved packages (devDependencies, caret ranges like the rest of `package.json`, versions published at least two weeks ago): `eslint`, `@eslint/js`, `typescript-eslint`, `eslint-plugin-boundaries`, `eslint-import-resolver-typescript` (needed so the plugin resolves the `@/` alias), and `eslint-plugin-react-hooks` (human approved 2026-12-04, after the cycle 4 merge). **Nothing else**; propose any further plugin to the human instead of installing it.
- `frontend/eslint.config.js` (flat config): `@eslint/js` recommended + `typescript-eslint` recommended (type-aware if the run time stays reasonable) + `eslint-plugin-react-hooks` recommended flat preset (recent versions add React Compiler rules such as purity / set-state-in-effect / refs: keep them, and include their counts in the per-rule report), boundaries elements: `api` (`src/api`), `shared` (`src/features/*/shared`), `feature` (`src/features/*/*`, captured by folder), `components` (`src/components`), `routes`, `auth`, `lib`, `test`. Rule: a feature may import `api`, `shared`, `components`, `lib`, `auth` and **only its own** feature folder; `assignments` is a feature like any other. Routes may import features. Generated files (`src/api/schema.d.ts`, `src/routeTree.gen.ts`) ignored.
- Move `features/hr/sites/format-date-time.ts` (+ test) to `features/hr/shared/format-date-time.ts` (`git mv`), update the ~12 importers. Any other cross-feature import the linter finds is fixed by moving to `shared/` or `src/api/`, never by an exception.
- Known cross-feature imports to fix (re-audit 2026-12-04): `employees/employee-schema.ts` imports `dateOfBirthProblem` from `portal/portal-schema` → move to `features/hr/shared/`; `employees/` ↔ `sites/` import each other's `*-api.ts` (list fetchers for the assignment choices and the site filter) → decide with the boundary rule (move the shared fetchers / keys to `src/api/` or a shared module), no exception.
- Pending on `main` (uncommitted, made after the cycle 4 merge): `.gitignore` now versions `.ai/current-plan.md`, AGENTS.md §7 steps 6-7 (plan committed with each cycle's code commit; reset after archiving), `docs/reviews/2026-12-04-architecture-assessment.md`, interaction log entries 8-12. Carry them onto `feat/slice-03-cycle-5` and include them in its first commit together with this plan file.
- API-layer rule (architecture review, approved 2026-12-04): ESLint forbids importing `@/api/client` outside `*-api.ts` files and `src/api/`; fix the existing leak in `components/layout/user-panel.tsx` by moving its call into an API module.
- Also enable `--report-unused-disable-directives` (Boy Scout rule 4 of the review).
- §4 Retry gap (from cycle 4): add a Retry button calling `refetch` to the load-error states of `candidates-page.tsx`, `employees-page.tsx`, `sites-page.tsx`, `candidate-detail-page.tsx`, each with a test; keep the existing alert texts.
- Fix every lint error at the root; no `eslint-disable` comments, no rule downgraded to silence existing code. If a rule produces many errors in a pattern the human might want to keep, stop and report counts per rule.
- `npm run lint` script (`eslint .`, zero warnings: `--max-warnings 0`); add it to CI's `frontend` job before type-check; add it to AGENTS.md §5 gate 3 and to the frontend-dev / code-auditor instructions only via AGENTS.md / `docs/rules/02-frontend-react.md` (do not edit `.claude/agents/*`). Update `docs/rules/02-frontend-react.md` §4 to say the boundary rule is enforced by ESLint.
- Gates: `npm run lint && npm run type-check && npm run test && npm run build`. Prove the boundary rule fires: show the lint error for a temporary sibling-feature import, then remove it.
- Delegation: one `frontend-dev` run for (a) packages + config + `lint` script + report of violation counts per rule (stop there if the counts are large), then (b) the fixes (`formatDate` / `dateOfBirthProblem` / list fetchers moves, Retry gap) in a second run. Main Session: CI `frontend` job lint step, AGENTS.md §5 gate 3, `code-auditor` (Sonnet), gates once, browser E2E (the moves touch user-facing pages), Human Gate 2. After approval and merge, archive this plan to `docs/plans/YYYY-MM-DD-slice-03-employees.md` with the final merge.
- Environment (cycle 4): E2E recipe in "Notes from cycle 3" still holds (stop / start the human's stack, wait for `/api/health`); `.env` holds `ADMIN_EMAIL` / `ADMIN_PASSWORD` (source it with `set -a; . ./.env; set +a`). Prettier reports style differences in ~122 files but is not a gate; do not reformat as part of cycle 5.

### Cycle 5 progress and human decisions (2026-12-04)

- Delegation (a) done: eslint ^10.15.0, @eslint/js ^10.0.1, typescript-eslint ^8.73.0 (`recommendedTypeChecked`, ~20 s full run), eslint-plugin-boundaries ^7.4.4, eslint-import-resolver-typescript ^4.4.5 (legacy `import/resolver` key: the plugin ignores `import/resolver-next`), eslint-plugin-react-hooks ^7.1.1. `no-unknown-files` / `no-unknown-dependencies` are errors. Allowances: `api` → `auth` (client attaches the token), test files may import any element. Main Session added the CI `npm run lint` step, AGENTS.md §5 gate 3 and the rules §4 ESLint sentence.
- First lint run: 82 errors — boundaries 33, no-unnecessary-type-assertion 33 (tests), unbound-method 8 (tests), require-await 5, only-throw-error 2 (`throw redirect(...)`), `@/api/client` 1 (`user-panel.tsx`), React Compiler rules 0.
- **Decision 1 (human): compose in routes.** `employee-assignments.tsx` / `site-assignments.tsx` move into `features/hr/assignments/`; the list fetchers + keys (`listSites`/`siteListKey`, `listEmployees`/`employeeListKey`) move to `src/api/`; the employee / site detail pages receive the assignments section as a prop / children from the route file. No boundary exception.
- **Decision 2 (human): fix every typed-rule hit at the root**: auto-fix the type assertions, standalone `vi.fn()` references for unbound-method, drop needless `async`, `only-throw-error` `allow` option for TanStack's redirect type (rule option, not a downgrade). No disables, no downgrades.
- Other boundary hits found: `candidates/` document pieces (`DocumentsSection`, `DocumentUploadForm`, `HistoryList`, `document-types`) used by `employees/` and `portal/` → `features/hr/shared/`; `CandidateApiError` used by `portal/` → `src/api/`.

- Delegation (b1) done: boundary moves (`features/hr/shared/`: `format-date-time`, `date-of-birth`, `document-types`, `document-upload-form`, `documents-section`, `history-list`, `save-blob`, `use-candidate-action`; `src/api/`: `candidate-api-error`, `employee-api-error`, `site-api-error`, `documents-api`, `employees-list-api`, `sites-list-api`, `me-api`), assignments sections in `assignments/` composed by the route files through an `assignments: (data) => ReactNode` render prop, `listSiteAssignments` moved to `assignments/assignments-api.ts` (throws `ApiFieldError`). Boundary rule proven to fire on a temporary `employees` → `sites` import.
- Delegation (b2) done: lint 0 / 0; `getByRole<HTMLInputElement>` instead of casts; `auth/__mocks__/userManager.ts` exports standalone `vi.fn()`s; `only-throw-error` `allow` `Redirect` from `@tanstack/router-core`; shared `features/hr/shared/load-error.tsx` (`LoadError`) used by all seven load-error states; Retry test per list page + candidate detail.
- Audit (Sonnet): PASS WITH NITS, no must-fix, no red line. Nits for the human: 1 `LoadError` takes two class props (a `variant` would be simpler); 2 Retry tests need 10 s waits because of the QueryClient's default 3 retries (robustness cycle item); 3 `employees-api.ts` re-exports `employeesQueryKey` (pre-existing); 4 `documents-api.ts` throws `CandidateApiError` for a generic download; 5 `site-api-error.ts` does not extend `ApiFieldError` (pre-existing). Deviation: candidate detail shows Retry on a 404 (`CandidateApiError` has no `status`); auditor suggests the robustness cycle fixes it together with a "Candidate not found" text.
- Main Session gates: lint clean (27 s), type-check clean, 298 Vitest (36 files), build OK; backend `-warnaserror` build 0 errors, 289 unit + 330 integration tests pass. `npm run build` rewrites `src/routeTree.gen.ts` with line endings only: `git checkout` it before committing.
- Browser E2E: not run locally (the auto-mode permission classifier denied stopping the human's local stack); the human APPROVED Human Gate 2 without it, so the CI `e2e` job on the merge is the E2E check.
- Human Gate 2 (2026-12-04): APPROVED, fix nits per recommendation. Main Session fixed nit 1 (`LoadError` now takes `variant: 'page' | 'inline'`; error text is `text-rose-700` everywhere, so the detail pages' error/not-found text changed from slate to rose) and nit 3 (`employeesQueryKey` imported from `@/api/query-keys`, re-export removed); gates re-run: lint clean, type-check clean, 298 Vitest, build OK. Nits 2, 4, 5 and the candidate-detail 404 Retry go to the robustness cycle.

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: Slice 03 cycle 5 (above) → robustness cycle (typed `Result` errors + one shared mapping, `IExceptionHandler` for `DomainException`, router `defaultErrorComponent` / `notFoundComponent`, QueryClient retry defaults; **before Slice 04**) → gates cycle (`.gitattributes` eol, OpenAPI drift check in CI, `AnalysisLevel latest-recommended` + `EnforceCodeStyleInBuild` + `.editorconfig`, measure first) → architecture cycle (ArchUnitNET, approved package, five rules, baseline if needed) → docs cycle (promote conventions to `docs/rules/`, fix drifted rule text, `05-golden-sample.md`, AGENTS.md step 7a). Optimistic concurrency (`xmin`) applies from Slice 04 on for long-lived edit forms. Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When this plan is archived after cycle 5, carry this section into the next `.ai/current-plan.md`.

## Cycle 3 scope (DONE) — kept for reference

Branch: `feat/slice-03-cycle-3`. Read "Fixed decisions", "API" (cycle 1 rows and the `EmployeeSummary` / `EmployeeDetail` / `UpdateEmployeeRequest` shapes), "Notes from cycle 1" and "Notes from cycle 2" (error keys), `docs/rules/02-frontend-react.md`, and the Slice 02 archive's "Notes from cycle 4/5" and "Environment facts" (frontend patterns). No backend change is expected; if the UI needs one, stop and report it instead of working around it. Simple, never quick-and-dirty. **Site assignments UI is NOT in this cycle** (cycle 4): do not render `activeSites` / `assignments` yet beyond what the types require.

### frontend-dev
About 15-20 files: split into two delegations, each ending with green gates.

**(a) List**
- Regenerate the TypeScript API types first (`npm run generate-api`); never hand-write payload interfaces.
- Route `/employees` + a navigation entry next to Candidates. Feature folder `features/hr/employees/`, following the Candidates / Sites page patterns (`*-api.ts`, page, table, TanStack Table v9 `useTable`).
- Table: full name, email, position, lifecycle status (badge), start date, created at; newest first as the API returns it. Lifecycle status filter sent to the server (`?lifecycleStatus=<EnumName>`); free-text filter client-side. A row opens the detail page. No "create" action (employees only come from conversion).

**(b) Detail**
- Route `/employees/$employeeId`: summary (name, email, position, lifecycle status, start date), the six personal / emergency fields, a link back to the candidate (`/candidates/$candidateId`), documents, history (oldest first). 404 → "Employee not found".
- Edit profile: a form sheet with all `UpdateEmployeeRequest` fields (whole-object replace; empty optional clears), client validation mirroring the server (required name / email / position, lengths from "Database schema", date of birth in the past and ≤ 120 years ago), server field errors from `errors.<field>[0]`, pending state; on success refresh the detail.
- Documents: list (type, file name, size, uploaded at) with download through the existing admin document-content endpoint (reuse `save-blob.ts`); upload with a type select restricted to `IdDocs`, `Qualifications`, `Other` (derive from the existing `features/hr/candidates/document-types.ts` constant, do not duplicate labels), PDF only and ≤ 10 MB client-side, note that uploads add a new document (no replacement). If shared components from `features/hr/candidates/` (document upload form, history) fit, reuse or move them to a shared place rather than copying.
- Candidate detail: replace the plain "employee (ID …)" text in `candidate-details-card.tsx` with a link to `/employees/$employeeId`.
- Tests: Vitest for the API module, list filter + navigation, detail states (loading, 404, error), edit validation + server errors + success, upload validation + success, download, candidate → employee link. New-code coverage ≥ 80%.
- Gates: `cd frontend && npm run type-check && npm run test && npm run build`.

### Main session
- `code-auditor` (model sonnet, reads only), re-run the frontend gates once. User-facing flow changes, so run the browser E2E per AGENTS.md §5 (existing specs; a new employees E2E is cycle 4's job unless trivial to add to the candidate full-journey spec). Human Gate 2.

## Cycle 2 scope (DONE) — kept for reference

Branch: `feat/slice-03-cycle-2`. Read "Fixed decisions", "Database schema" (`employee_sites`), "API" (cycle 2 rows and the response shapes), **"Notes from cycle 1"** (structure, the 400-only `ToActionResult`, lock-test technique, test kits, dotnet-ef command) and, in the Slice 02 archive, "Environment facts" (`SiteRules.cs` unique-violation catch, hand-written SQL for indexes EF cannot model). Simple, never quick-and-dirty. **Write the failing tests first and run them red.**

### backend-dev
The cycle is roughly 15-20 files; one delegation unless the plan written before the first edit passes ~15 files, then split (a) entity + migration + assign / end, (b) site assignments endpoint + list filter + `activeSites` + spec integration test.
- `EmployeeSite` entity (`Employees/EmployeeSite.cs`, `AuditableEntity`, `Guid.CreateVersion7`): `Create(employeeId, site, roleAtSite, startDate)` refuses an inactive site (`DomainException`); `End(endDate)` refuses an already-ended assignment and an end date before the start date (`DomainException`), sets `EndDate` and `IsActive = false`. No hard delete anywhere. Private setters; no public computed properties.
- `EmployeeSiteConfiguration` + migration `AddEmployeeSites`: table, FKs (restrict), `ux_employee_sites_active` partial unique index, the two CHECK constraints, index on `site_id` (EF `HasCheckConstraint` / `HasFilter` where it can; hand-written SQL otherwise). Add the configuration to `HrDbContext.OnModelCreating` explicitly.
- Slices `AssignSite` (`POST /employees/{id}/sites`), `EndAssignment` (`POST /employees/{id}/sites/{assignmentId}/end`), `ListSiteAssignments` (`GET /api/admin/sites/{id}/assignments` on `SitesController`). Validators registered by hand. Assign: transaction → `LockEmployeeByIdAsync` → site read `FOR SHARE` → domain checks (unknown / inactive site, existing active assignment) → insert + `SiteAssigned` audit row (detail = site name) → commit `CancellationToken.None`; catch the `ux_employee_sites_active` unique violation → 409. End: lock employee, load the assignment of that employee (another employee's assignment id → 404), `End`, `SiteAssignmentEnded` audit row (detail = site name), commit.
- Add a 409 branch to `EmployeesController.ToActionResult` (key `status`, user-safe sentence), keep 400 for validation.
- `ListEmployees`: `?siteId=` (employees with an active assignment there; unknown site id → empty list); `EmployeeSummary.activeSites` and `EmployeeDetail.assignments` (active first, then ended, newest start first).
- Regenerate `openapi.json`.
- Tests:
  - Unit: create refuses an inactive site; `End` sets both fields; second `End` throws; end before start throws; same-day end allowed.
  - Integration: 401 / 403 on the three endpoints; assign happy path + audit row; inactive site → 409; unknown site → 409; duplicate active → 409; re-assign after end → 201 (new row, old row kept); end happy path + audit; end twice → 409; end date before start → 400; assignment of another employee → 404; unique-index race (two concurrent assigns → one 201, one 409); assign racing a site deactivation ends in a serial outcome (lock test with `FOR NO KEY UPDATE`-style technique from "Notes from cycle 1", seen failing without the `FOR SHARE`); raw SQL shows the ended row still exists.
  - **Spec integration test**: assign one employee to 2 sites → both `GET /sites/{id}/assignments` list the employee and `?siteId=` finds them for each → end 1 → that site lists the assignment as ended (`isActive: false`, `endDate` set), the other as active; `?siteId=` of the ended site no longer finds the employee; `EmployeeDetail.assignments` shows one active, one historical.
- Gates: `dotnet build backend/CoreSuite.slnx -warnaserror`, `dotnet test backend/CoreSuite.slnx`; new-code coverage ≥ 80%.

### Main session
- `code-auditor` (model sonnet, reads only), re-run the backend gates once, Human Gate 2. No frontend change, so no browser E2E.

## Cycle 1 scope (DONE) — kept for reference

Branch: `feat/slice-03-cycle-1`. Read "Fixed decisions", "Database schema", "API" (cycle 1 rows) and, in the Slice 02 archive, "Notes from cycle 2" (field encryption design), "Notes from cycle 3" (Employee, conversion, actor, structure) and "Environment facts". Simple, never quick-and-dirty. **Write the failing tests first.**

### backend-dev
- `Employee`: add the six protected fields to `Employee.ProtectedFields` (`Required: false`) and `StartDate` (`DateOnly?`); `Employee.Create` takes them (conversion passes the candidate's values); entity method `UpdateProfile(...)` (trim, length checks, `DomainException` / `ArgumentException` consistent with existing entities). `date_of_birth` ciphertext holds the ISO date, as on the candidate. Do not add public computed properties (model guard tests).
- `EmployeeConfiguration`: `Ignore` the new plain properties, shadow columns via the existing `ProtectedFields` loop; `start_date`. Confirm `FieldEncryptionInterceptor` handles the extra Employee fields (it already lists `Employee`). Extend the Employee model guard test.
- Migration `AddEmployeeProfile` (dotnet-ef 10.0.15 from a temp tool path), non-destructive.
- `ConvertCandidateHandler` / `Candidate.ConvertToEmployee`: copy the six fields.
- Slices under `Features/Employees/<Name>/`: `ListEmployees`, `GetEmployee`, `UpdateEmployee` (validator registered by hand in `AddHrModule`; row lock; `ProfileUpdated` audit row with no values), `UploadEmployeeDocument`. A lock helper `db.LockEmployeeByIdAsync` next to `CandidateLocks`.
- Employee upload: allowed types `IdDocs`, `Qualifications`, `Other` (others → 400 `errors.documentTypeId[0]`); reuse `PdfUploadRules`; always inserts a new `Document` (`EmployeeId` set, `CandidateId` null; `Document.EmployeeId` is private-set today, so add a creation path rather than reflection). **Extract the store-then-save-with-cleanup part of `CandidateDocumentStore`** (upload to storage, delete the stored file when the save fails, never cancellable) so both stores share it instead of copying it. Audit `DocumentUploaded` with the type code on the employee.
- Audit helper for employees next to `AddCandidateAction` (e.g. `db.AddEmployeeAction(employee, action, actor, now, detail)`), constants in an `EmployeeAuditActions` class.
- `EmployeesController` actions ≤ 15 lines; regenerate and commit `openapi.json`.
- Tests:
  - Unit: `UpdateProfile` trims, enforces lengths, clears optional fields; `Create` copies fields.
  - Integration: 401 / 403 on every new endpoint; list + `?lifecycleStatus=` (+ numeric value → 400); get 404; detail includes candidate id, documents handed over at conversion, history; update happy path, validation 400 per field, 404, audit row with admin actor and empty reason; raw SQL read of each new encrypted column is not plain text; ciphertext moved to another employee row fails to decrypt; conversion copies the six fields; employee upload: allowed types, disallowed type 400, non-PDF 400, two uploads of the same type keep two rows, DB failure leaves no orphan file, download through `GET /api/admin/documents/{id}/content` is byte-identical.
- Gates: `dotnet build backend/CoreSuite.slnx -warnaserror`, `dotnet test backend/CoreSuite.slnx`; new-code coverage ≥ 80%. Before committing, `git checkout -- backend/src/CoreSuite.Api/openapi.json` if the only change is CRLF.

### Main session
- `code-auditor` (model sonnet, reads only), re-run the backend gates once, Human Gate 2. No frontend change, so no browser E2E.

## Notes from cycle 1 (apply in cycles 2-4)

Status: approved by the human 2026-12-03 (accepting the forced-failure test technique and the non-discriminating update lock test as reported) and merged to `main`.

- Gate results (Main Session re-run): build 0 warnings; 281 unit, 290 integration, 0 failures (start of slice: 262 / 238). `code-auditor` (Sonnet): PASS WITH NITS, no must-fix, no red line; nits 1-3 fixed in one resumed round (verified by the gates, not re-audited); nit 4 (openapi.json is real content, keep it) needed no change. Part (a) tests were written first but not run red; part (b) and the fix round were failing-first.
- Structure: `Employees/EmployeeProfile.cs` (record of the six fields + `StartDate`); `Employee.Create(..., EmployeeProfile? profile = null)` delegates to `UpdateProfile` (validates all values before assigning; blank optional → null; too-long optional → `DomainException`, mapped to 400 under key `profile` as a backstop behind the validator). `Employees/EmployeeLocks.cs` → `db.LockEmployeeByIdAsync` (`FOR UPDATE`). `Features/Employees/EmployeeResponses.cs` holds `EmployeeSummary`, `EmployeeDetail` (flat), `EmployeeHistoryEntry`, `EmployeeErrors`, `db.BuildDetailAsync`. Audit: `AuditLog.EmployeeEntity`, `EmployeeAuditActions` (`ProfileUpdated`, `DocumentUploaded`), `db.AddEmployeeAction(employee, action, actor, now, detail)`.
- Upload: `Features/Documents/DocumentFileCommit.cs` (`StoreAndCommitAsync<T>(transaction, file, saveAsync, ct)`) is the shared store → save → delete-on-failure → commit step used by `CandidateDocumentStore` and `UploadEmployeeDocumentHandler`; reuse it for any later upload (Slice 04 contracts). `Document.ForEmployee(...)`; `DocumentTypeIds.AllowedForEmployees`. Disallowed type → 400 "This document type cannot be uploaded for an employee."; documents ordered by type, then oldest first.
- **`EmployeesController.ToActionResult` maps NotFound → 404 and everything else → 400**: cycle 2 must add a 409 branch (inactive / unknown site, duplicate active, already ended) under `errors.status` or a field key, consistent with the error contract.
- Lock tests: `EmployeeUploadLockTests` holds `FOR NO KEY UPDATE` (a plain `FOR UPDATE` would also block the document FK's key-share lock and pass without the handler lock); it was seen failing with the lock removed. `Update_waits_for_the_row_lock_of_the_employee` does not discriminate (the handler's own `UPDATE` waits either way) — known test limitation, not a code defect. Cycle 2's `employee_sites` FK to employees has the same effect: use `FOR NO KEY UPDATE` in its lock tests.
- Test helpers: `EmployeeTestKit` (`factory.NewEmployeeAsync(admin)` = approved + converted candidate with the six fields, `GetDetailAsync`, `PutAsync`, `ValidUpdate`, `EmployeeAsync`, `EmployeeAuditAsync`, `RawColumnAsync`), `EmployeeUploadKit`. A forced save failure: a fake `ICurrentUser` with a 101-character actor (`audit_logs.actor` is 100).
- Pitfalls: EF1002 rejects `SqlQueryRaw` with interpolation under `-warnaserror` (use `SqlQuery` with aliases). `dotnet-ef` failed with "Unable to retrieve project metadata" until `dotnet restore backend/CoreSuite.slnx`; then from `backend/`: `dotnet-ef migrations add <Name> -p src/Modules/CoreSuite.Modules.Hr -s src/CoreSuite.Api --context HrDbContext -o Migrations --no-build`.
- Migration `AddEmployeeProfile`: six nullable `text` + one nullable `date` column, non-destructive.

## Notes from cycle 2 (apply in cycles 3-4)

Status: approved by the human 2026-12-03 and merged to `main`.

- Gate results (Main Session re-run): build 0 warnings; 289 unit, 330 integration, 0 failures. `code-auditor` (Sonnet): PASS WITH NITS, no must-fix, no red line. Nits 1-2 fixed (end-assignment lock test; raw-SQL constraint tests + a handler test reaching the `ux_employee_sites_active` catch). Nits 3-5 needed no change. Part (a) red was compile-only; part (b) and the fix round were behavioural red; every lock test was seen failing with its lock removed.
- Structure: `Employees/EmployeeSite.cs` (+ `EmployeeSiteConfiguration.cs`, migration `AddEmployeeSites`, all constraints modelled in EF). `Features/Employees/AssignSite/AssignSite.cs`, `EndAssignment/EndAssignment.cs`, `EmployeeSiteResponse.cs` (`EmployeeSiteResponse`, `EmployeeSiteErrors`), `EmployeeSiteQueries.cs` (`ListAssignmentsOfAsync`, batched `ListActiveSitesAsync`). `Features/Sites/ListSiteAssignments/ListSiteAssignmentsHandler.cs` (holds `SiteAssignmentResponse`). Audit actions `SiteAssigned`, `SiteAssignmentEnded`.
- **Error contract (frontend needs this)**: assign / end — 404 employee or assignment not found; 409 under `errors.status[0]` for unknown site, inactive site, duplicate active assignment, already ended; 400 under `errors.endDate[0]` for end before start, `errors.roleAtSite[0]` / `errors.siteId[0]` / `errors.startDate[0]` for validation. A missing date → 400. When a site is inactive AND already assigned, the "already assigned" message wins (both 409). `GET /sites/{id}/assignments` unknown site → 404 (inline `Problem`).
- `activeSites` is ordered by site name; `assignments` / site assignments: active first, then newest start first. `roleAtSite` is `''` when none.
- Test kit: `EmployeeSiteKit` (`AssignAsync`, `AssignOkAsync`, `EndAsync`, `NewSiteAsync(admin, active)`, `AssignmentsOfAsync`, `ErrorAsync`). The unique-index catch test uses `SET LOCAL session_replication_role = replica` (needs the Testcontainers superuser).
- Environment: the test console output is in Chinese (grep `失败` / `已通过`). `dotnet-ef` 10.0.15 was installed to the session scratchpad (gone next session; reinstall to a temp tool path if a migration is needed).

## Notes from cycle 3 (apply in cycle 4)

Status: approved by the human 2026-12-03 (fix nits 1, 2, 3, 7; accept 4-6) and merged to `main`. E2E was not re-run after the nit round (7/7 before it).

- Gate results (Main Session re-run): type-check clean, 222 Vitest (28 files, was 186 / 24), build OK; browser E2E 7/7 on the isolated stack (existing specs; no employees spec yet, that is cycle 4). Coverage of `features/hr/employees` 99.3 % statements / 94.6 % branches (reported by the dev agent). `code-auditor` (Sonnet): PASS WITH NITS, no must-fix, no red line.
- Structure: `features/hr/employees/` — `employees-api.ts` (`getEmployees`, `getEmployee`, `updateEmployee`, `uploadEmployeeDocument`, `EmployeeApiError` with `status` / `fieldErrors`; keys `employeesQueryKey = ['employees']`, `employeeDetailKey(id)`, list `['employees','list',status|'all']`), `employees-page.tsx`, `employees-table.tsx`, `lifecycle-status-badge.tsx`, `employee-detail-page.tsx`, `employee-details-card.tsx`, `employee-form-sheet.tsx`, `employee-schema.ts`, `employee-documents.tsx`, `employee-history.tsx`. Routes `routes/employees/index.tsx`, `routes/employees/$employeeId.tsx`. `formatDate` (date-only, UTC-pinned) in `features/hr/sites/format-date-time.ts`. Test fixtures `test/employees.tsx` (`noor`, `omar`, `serveEmployees`, `serveEmployeeDetail`, `employeeDetailOf`).
- Shared extractions in `features/hr/candidates/`: `DocumentsSection` (in `candidate-documents.tsx`), `HistoryList` (in `candidate-history.tsx`), `DocumentUploadForm` gained `note` / `queryKey` props, `useCandidateAction(queryKey)`, `employeeDocumentTypes` in `document-types.ts`. Candidate detail shows a "View employee" link.
- Audit nits: the human chose to fix 1, 2, 3, 7 (fixed in one resumed round: `api/api-field-error.ts` shared `ApiFieldError` base, `api/query-keys.ts` shared `employeesQueryKey`, `useCandidateAction().run(action, alsoRefresh?)`, sheet ignores close while saving; 228 Vitest / 29 files; the convert-refresh test was seen failing with the fix removed by the Main Session) and accept 4, 5, 6 as is. Original list: 1 `use-candidate-action.ts` imports `EmployeeApiError` (two-way feature coupling); 2 `employee-details-card.tsx:13` `??` shows blank for `''`; 3 edit sheet can be closed by overlay / Escape mid-request; 4 `startDate` check uses lax `Date.parse`; 5 sheet has no close animation; 6 a `formatDate` test title overstates TZ coverage; 7 converting a candidate does not invalidate the employees list.
- Environment: the human's own `human-resource-management` Compose stack holds 80/443; stop it (`docker compose -p human-resource-management stop`, volumes kept) before the E2E stack and `start` it afterwards (human approved this). Wait for `https://localhost/api/health` = 200 before `npm run e2e`: the first run without the wait failed `apply.spec.ts` "unknown link" with "Something went wrong" (API still starting); 7/7 after the wait.

## Notes from cycle 4 (apply in cycle 5)

Status: approved by the human 2026-12-04 (after the nit fix round) and merged to `main`.


- Gate results (Main Session re-run): type-check clean, 262 Vitest (33 files, was 228 / 29), build OK; browser E2E 8/8 on the isolated stack (new `employees.spec.ts` included). Coverage reported by the dev agents: new employees files 94-100 % statements (`end-assignment-dialog.tsx` 67 % branches), `features/hr/sites/site-*` 100 % / 98.7 %.
- `code-auditor` (Sonnet): FAIL with one must-fix — `e2e/employees.spec.ts` `rowA.getByText('Supervisor')` matched the position "Site Supervisor" too (strict-mode violation, also seen in the first E2E run). Fixed by the Main Session inline (`{ exact: true }` on `Supervisor` / `Cover`) together with nit 1 (site A filter now waits for "No employees at this site"). Not re-audited; verified by E2E 8/8.
- Open nits for the human: 2 `assignment-form-support.ts` imports `errorMessage` from `candidates/use-candidate-action` (move to `api/api-field-error.ts`), and sites ↔ employees two-way feature imports (dialogs reused by the site page); 3 assign dialog shows no error text if the sites / employees select query fails; 4 lax `Date.parse` refine (same as accepted cycle 3 nit 4); 5 test gaps: end dialog in-flight close blocking, "End" hidden on ended rows after refresh on the employee page, `/sites` vs `/sites/` route; 6 duplicated Active / Ended badge markup in `employee-assignments.tsx` and `site-assignments.tsx`; 7 nested ternary in the `employees-page.tsx` empty state.
- Structure: `features/hr/employees/` — `assignments-api.ts`, `assignment-form-support.ts` (`refreshAssignments`, `showServerErrors`), `assign-site-dialog.tsx` (`employeeId?` / `siteId?`, the missing one becomes a select), `end-assignment-dialog.tsx`, `employee-assignments.tsx`. `features/hr/sites/` — `site-detail-api.ts` (`getSite` via the existing `GET /api/admin/sites/{id}`, `listSiteAssignments`, `siteDetailKey` under `['sites']`), `site-detail-page.tsx`, `site-assignments.tsx`. Routes `routes/sites/index.tsx` (test moved byte-identical) + `routes/sites/$siteId.tsx`; sites table opens the detail through the name link only. `siteAssignmentsKey(siteId)` in `api/query-keys.ts`. Employees list shows "None" for no active sites (a dash would clash with an existing test).

- **Fix round (2026-12-04, human APPROVED the nit plan)**: delegation 1 (nits 2, 3, 6) and delegation 2 (nits 4, 5, 7) done. Re-audit (Sonnet): PASS WITH NITS, no must-fix, no red line; it accepted the "site fixed" test change and the `type='text'` date tests (defence in depth). Re-audit nits 1-4 fixed by resuming delegation 2: `iso-date` built with `new Date(0).setUTCFullYear` (years 0-99), list key factories `employeeListKey(status?, siteId?)` in `employees-api.ts` and `siteListKey(includeInactive)` in `sites-api.ts` (no hand-built list keys left), Retry on the site assignments, employee detail and site detail load errors (not on 404), `ChoiceSelect` `placeholder` prop. Re-audit nits 5-6 (cross-feature imports) scheduled into cycle 5; nit 7 needed no change.
- Final gates (Main Session): type-check clean, 294 Vitest (34 files), build OK, browser E2E 8/8. Coverage (dev agent): `assignments` 100 / 95.2 %, `sites` 99.3 / 99.1 %, all files 99.5 / 96.0 %.
- Pre-existing §4 gap found (not in cycle 4 scope): `candidates-page.tsx`, `employees-page.tsx`, `sites-page.tsx`, `candidate-detail-page.tsx` show "Reload the page to try again" without Retry. Scheduled into cycle 5 unless the human says otherwise.
- The cycle 4 fix round's new files were never committed before being moved, so git shows `assignments/*` as added, not renamed.

## CI speed-up (between cycles 2 and 3, merged 2026-12-03)

- `feat/ci-speedup-1` merged: tests run once with coverage in the `sonar` job (Vitest in the background), `backend` = `-warnaserror` build only, fork PRs test in `backend` / `frontend`, NuGet / Sonar / Docker `type=gha` caches, scanner pinned 12.1.0, `paths-ignore` docs / md. See `docs/rules/03-verification.md` §5.
- Measured: baseline run 47071831111 total 7m40s (sonar 5m46s, deploy 1m50s). First run after merge 47077135941: sonar 5m22s, deploy 2m46s (empty Docker cache being written), total 8m11s. Runner minutes per run fell by about 3 min (backend 2m40s → 1m05s, frontend 1m22s → 30s).
- **Cache check done at cycle 3's merge** (run 47088293941, success, total 6m27s vs 7m40s baseline): Build and push api 9 s (was 43 s; backend unchanged, cache hit), web 31 s (was 28 s; frontend changed, cache miss expected), deploy job 1m14s (was 1m50s). Keep the gha cache as is; no `feat/ci-speedup-2` needed.
- SonarCloud pull-request analysis fails ("Could not find the pullrequest with key '1'"): the SonarCloud project `ChrisWu365_workforce-management-system` is bound to another repository name. The human must rebind it before PR analysis can work; push-to-main analysis is unaffected.

## Agent usage log

| Cycle | Role | Agent | Brand / model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|---|
| 1 | Main | orchestrator | Anthropic Claude Code / `claude-opus-5-5` (human switched models during the turn) | whole cycle (incl. Slice 03 Phase 1 planning) | 8 min 52 s active (wall 4 h 14 min) | output 35,830 / fresh input 202,808 / cache read 4,574,478 | 47 |
| 1 | Sub | `backend-dev` | Anthropic / Sonnet | (a) profile, migration, conversion, list / get / update | 8 min 33 s | 149,002 | 40 |
| 1 | Sub | `backend-dev` | Anthropic / Sonnet | (b) employee upload + `DocumentFileCommit` extraction | 6 min 46 s | 93,538 | 57 |
| 1 | Sub | `code-auditor` | Anthropic / Sonnet (overridden at spawn) | audit (read only, no suites) | 1 min 28 s | 54,347 | 7 |
| 1 | Sub | `backend-dev` (resumed (b)) | Anthropic / Sonnet | audit fix round (3 nits) | 3 min 22 s | 103,377 (includes re-read context) | 9 |
| 2 | Main | orchestrator | Anthropic Claude Code / `claude-opus-5-5` | whole cycle (incl. `feat/ci-speedup-1`; two transcripts) | 34 min 34 s active (wall 1 h 19 min) | output 38,538 / fresh input 126,821 / cache read 4,480,635 | 47 |
| 2 | Sub | `backend-dev` | Anthropic / Sonnet | (a) entity, migration, assign / end | 7 min 42 s | 91,119 | 30 |
| 2 | Sub | `backend-dev` | Anthropic / Sonnet | (b) site assignments endpoint, `siteId` filter, `activeSites`, spec test | 4 min 23 s | 58,645 | 15 |
| 2 | Sub | `code-auditor` | Anthropic / Sonnet (overridden at spawn) | audit (read only, no suites) | 0 min 50 s | 48,273 | 7 |
| 2 | Sub | `backend-dev` (resumed (a)) | Anthropic / Sonnet | audit fix round (nits 1-2: lock + constraint tests) | 4 min 14 s | 103,661 (includes re-read context) | 10 |
| 3 | Main | orchestrator | Anthropic Claude Code / `claude-opus-5-5` | whole cycle | 11 min 43 s active (wall 35 min) | output 20,234 / fresh input 76,848 / cache read 3,483,220 | 36 |
| 3 | Sub | `frontend-dev` | Anthropic / Sonnet | (a) employees list | 3 min 7 s | 58,685 | 22 |
| 3 | Sub | `frontend-dev` | Anthropic / Sonnet | (b) employee detail, edit, documents, candidate link | 3 min 59 s | 87,814 | 16 |
| 3 | Sub | `code-auditor` | Anthropic / Sonnet (overridden at spawn) | audit (read only, no suites) | 0 min 45 s | 60,370 | 6 |
| 3 | Sub | `frontend-dev` (resumed (b)) | Anthropic / Sonnet | audit fix round (nits 1, 2, 3, 7) | 1 min 54 s | 99,535 (includes re-read context) | 6 |
| 4 | Main | orchestrator | Anthropic Claude Code / `claude-opus-5-5` | whole cycle (incl. inline E2E selector fix) | 24 min 41 s active (wall 10 h 6 min) | output 66,306 / fresh input 209,085 / cache read 9,998,894 | 69 |
| 4 | Sub | `frontend-dev` | Anthropic / Sonnet | (a) employee assignments, list site filter | 7 min 26 s | 88,477 | 25 |
| 4 | Sub | `frontend-dev` | Anthropic / Sonnet | (b) site detail page, route move, employees E2E | 6 min 39 s | 100,748 | 20 |
| 4 | Sub | `code-auditor` | Anthropic / Sonnet (overridden at spawn) | audit (read only, no suites) | 1 min 48 s | 66,642 | 10 |
| 4 | Sub | `frontend-dev` | Anthropic / Sonnet | fix round 1 (nits 2, 3, 6: assignments folder, choices, load states, badge) | 3 min 38 s | 52,710 | 13 |
| 4 | Sub | `frontend-dev` | Anthropic / Sonnet | fix round 2 (nits 4, 5, 7: iso-date, tests, empty-state lookup) | 5 min 33 s | 44,169 | 14 |
| 4 | Sub | `code-auditor` | Anthropic / Sonnet (overridden at spawn) | re-audit (read only, no suites) | 1 min 11 s | 52,086 | 6 |
| 4 | Sub | `frontend-dev` (resumed fix round 2) | Anthropic / Sonnet | re-audit nits 1-4 (iso-date years, key factories, Retry, placeholder) | 1 min 56 s | 61,315 (includes re-read context) | 8 |
| 5 | Main | orchestrator | Anthropic Claude Code / `claude-opus-5-5` | whole cycle (incl. `feat/acceptance-criteria-1`) | 27 min 50 s active (wall 1 h 42 min) | output 66,281 / fresh input 159,053 / cache read 7,757,556 | 56 |
| 5 | Sub | `frontend-dev` | Anthropic / Sonnet | (a) ESLint packages, config, lint script, per-rule report | 7 min 22 s | 74,795 | 31 |
| 5 | Sub | `frontend-dev` | Anthropic / Sonnet | (b1) boundary moves, route composition, `@/api/client` leak | 6 min 13 s | 93,630 | 28 |
| 5 | Sub | `frontend-dev` | Anthropic / Sonnet | (b2) typed-rule fixes, Retry gap (`LoadError`), import order | 15 min 28 s | 85,356 | 45 |
| 5 | Sub | `code-auditor` | Anthropic / Sonnet (overridden at spawn) | audit (read only, no suites) | 1 min 10 s | 87,480 | 13 |

Main Session rows backfilled on 2026-12-04, at the human's request, from the session transcripts with `node scripts/session-usage.mjs` (one transcript per `/clear`, matched to the cycle by its git branch). Elapsed = active time (model replies and the Main Session's own tool calls; waits for the human and for background sub-agents excluded), wall-clock in brackets. Tokens are split because every Main Session request re-reads the conversation from cache, so its cache reads are not comparable with the sub-agent totals. This is the only edit to this archived plan.
