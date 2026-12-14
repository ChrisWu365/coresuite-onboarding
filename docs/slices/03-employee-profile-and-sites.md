# Slice 03: Employee Profile & Many-to-Many Site Assignments

## Goal
Allow Admins to manage employee profiles and assign employees to multiple work sites while preserving full assignment history.

## Scope
1. **Employee Profile Management**:
   - Endpoints & UI for listing employees (filterable by `LifecycleStatus` and `SiteId`), viewing full employee details (linked back to original `Candidate` submission), updating personal/employment fields, and uploading additional categorized `Document` files directly to an employee.
2. **Many-to-Many Site Assignments (`EmployeeSite`)**:
   - Explicit join entity `EmployeeSite` (`Id`, `EmployeeId`, `SiteId`, `RoleAtSite`, `StartDate`, `EndDate`, `IsActive`).
   - Endpoints & UI on Employee detail page (and Site detail page) to:
     - Assign an employee to one or more active `Site` records.
     - End/unassign a site assignment by setting `EndDate` and `IsActive = false` (retaining the historical record).
   - Prevent assigning an employee to an inactive `Site`, or creating duplicate active assignments for the same `(EmployeeId, SiteId)` pair.

## Key Verification Requirements
- **Domain Invariant Test**: Cannot assign an employee to an inactive site; ending an assignment preserves the database row (`EndDate` populated, never hard-deleted).
- **Integration Test (Testcontainers)**: Assign one employee to 2 sites -> verify both sites show the employee -> end 1 assignment -> verify active vs historical assignment queries.

## Acceptance Criteria

Status: **CONFIRMED** (as implemented; reverse-engineered from the code and tests and confirmed by the human on 2026-12-04). Medium gaps are scheduled into the robustness cycle; Low gaps are deferred, neither scheduled nor accepted. Evidence in brackets: integration tests in `CoreSuite.IntegrationTests`, unit tests (UT), Vitest files, E2E specs. Base route `api/admin/employees` (Admin policy); the list filter parameter is `lifecycleStatus`.

### List and filters
- **AC-03.1** Given an admin, When GET the list, Then `200` with all employees newest first, each with its active site names. [`EmployeesReadTests.List_returns_employees_newest_first_with_the_summary_fields`, `SiteAssignmentsListTests`]
- **AC-03.2** Given `?lifecycleStatus=<name>` (case-insensitive), Then only that status; a number or undefined name gives `400` naming the parameter. [`EmployeesReadTests`]
- **AC-03.3** Given `?siteId=`, Then only employees with an active assignment there, combinable with the status filter; an unknown site gives `200` with an empty list. [`SiteAssignmentsListTests`]
- **AC-03.4** Given no credentials or a non-admin token, When calling any employee endpoint, Then `401` / `403` and nothing is stored. [`EmployeesAuthorizationTests`, `EmployeeSitesAuthorizationTests`, `EmployeeUploadTests.Refused_requests_return_401_or_403_and_store_nothing`]
- **AC-03.5** Given the list page, Then text search (name / email / position) runs client-side, status and site filters go to the server, and loading, error with Retry, empty and filtered-empty states are shown. [`employees-page.test.tsx`]

### Detail
- **AC-03.6** Given an employee id, When GET `/{id}`, Then `200` with the decrypted profile, the employee's documents, assignments (active first, then ended, newest start first) and history oldest first. [`EmployeesReadTests.Detail_*`, `SiteAssignmentsListTests`]
- **AC-03.7** Given an unknown employee id, When GET, PUT, upload, assign or end, Then `404`. [`EmployeesReadTests.An_unknown_employee_returns_404`, `EmployeeSitesAssignTests.An_unknown_employee_returns_404`]
- **AC-03.8** Given a conversion, Then the six profile fields are copied and the candidate keeps its own; PII columns are ciphertext bound to row and column. [`EmployeeConversionProfileTests`, `EmployeeEncryptionTests`]
- **AC-03.9** Given missing profile fields, Then the UI shows "Not provided"; an unknown id shows "Employee not found"; a link to the original candidate is shown. [`employee-detail-page.test.tsx`]

### Profile update (PUT `/{id}`, whole-object replace)
- **AC-03.10** Given a valid body, Then `200` with the new detail; blank or null optional fields are cleared. [`EmployeesUpdateTests.Update_replaces_the_whole_profile…`]
- **AC-03.11** Given invalid values, Then `400` keyed by field and nothing changes. Required: fullName, email (valid), positionTitle. Max: name 200, email 320, position 200, phone 50, address 500, relationship 100. Date of birth in the past and within 120 years. [`EmployeesUpdateTests.Update_with_an_invalid_value_returns_400_under_that_field_and_changes_nothing`, `EmployeeProfileTests` UT]
- **AC-03.12** Given two concurrent edits, Then they run in turn under a row lock and the last write wins. [`EmployeesUpdateTests.Update_waits_for_the_row_lock_of_the_employee`]
- **AC-03.13** Given the edit sheet, Then it prefills, validates like the server, maps server errors to fields and ignores Escape while saving. [`employee-form-sheet.test.tsx`]

### Documents (POST `/{id}/documents`)
- **AC-03.14** Given a PDF ≤ 10 MB and type IdDocs, Qualifications or Other, Then `201`, stored encrypted, audited `DocumentUploaded` with the type code; many documents per type are kept. [`EmployeeUploadTests`]
- **AC-03.15** Given a missing, empty, > 10 MB, control-character-named or non-PDF file, or a missing / unknown / disallowed type, Then `400` with the matching message. [`EmployeeUploadTests` for type and non-PDF; size, empty and name rules tested only at candidate / unit level]
- **AC-03.16** Given a failing database save, Then the stored file is removed and no row or audit entry remains; an upload waits for the employee row lock. [`EmployeeUploadFailureTests`, `EmployeeUploadLockTests`]
- **AC-03.17** Given the upload form, Then only the three types are offered and a missing, non-PDF or > 10 MB file is rejected client-side. [`employee-detail-page.test.tsx`]

### Site assignments
- **AC-03.18** Given an active site, When POST `/{id}/sites` with startDate and optional role, Then `201`, role trimmed (missing → ""), audit `SiteAssigned` with the site name. [`EmployeeSitesAssignTests.Assigning_creates_an_active_assignment_and_an_audit_row`]
- **AC-03.19** Given one employee at two sites or two employees at one site, Then both are allowed; after an end, re-assigning creates a new row. [`EmployeeSitesAssignTests`]
- **AC-03.20** Given an active assignment for the same pair, Then `409` "already assigned"; an inactive site gives `409` "The site is not active."; an unknown site gives `409`. [`EmployeeSitesAssignTests`]
- **AC-03.21** Given an empty siteId, a missing startDate or a role > 100, Then `400` under the field. [`EmployeeSitesAssignTests.Invalid_fields_return_400_under_their_own_key`]
- **AC-03.22** Given two identical assigns at once, Then one row (employee row lock, partial unique index `ux_employee_sites_active` as backstop → `409`); a concurrent site deactivation is serialised. [`EmployeeSitesConcurrencyTests`, `EmployeeSiteConstraintTests`]
- **AC-03.23** Given an active assignment, When ended with endDate ≥ startDate, Then `200`, inactive, audit `SiteAssignmentEnded`; the row is kept. [`EmployeeSitesEndTests`]
- **AC-03.24** Given endDate < startDate or missing, Then `400` under `endDate`; an already ended assignment gives `409` and keeps the first end date; another employee's or unknown assignment gives `404`. [`EmployeeSitesEndTests`]
- **AC-03.25** Database check constraints enforce `is_active = (end_date IS NULL)` and `end_date >= start_date`. [`EmployeeSiteConstraintTests`]
- **AC-03.26** Given GET `/api/admin/sites/{id}/assignments`, Then `200` with employee details, active first then ended; unknown site `404`. [`SiteAssignmentsListTests`]
- **AC-03.27** Given the assign / end dialogs (employee page and site page), Then they validate before sending, show a `409` as a form message, refresh employee and site data; an inactive site offers no Assign. [`assign-site-dialog.test.tsx`, `end-assignment-dialog.test.tsx`, `employee-assignments.test.tsx`, `site-detail-page.test.tsx`]

### Audit and journey
- **AC-03.28** Given a profile update, assign, end or upload, Then one audit row with the actor and no personal values is written in the same transaction. [`EmployeesUpdateTests.Update_writes_an_audit_row_with_the_admin_actor_and_no_values`]
- **AC-03.29** Given the browser, Then the admin assigns an employee to two sites, ends one, and both site pages show it correctly. [`employees.spec.ts`]

### Robustness cycle (CONFIRMED by the human 2026-12-04; closes GAP-03.1 via AC-01.32-34, GAP-03.2, 03.3)
- **AC-03.30** Given a `siteId` that does not exist, When assigning, Then `404`.
- **AC-03.31** Given an assignment start date before the employee's start date, When assigning, Then `400` under `errors.startDate`. Future start dates stay allowed.
- **AC-03.32** Given an end date after today (`Pacific/Auckland`), When ending an assignment, Then `400` under `errors.endDate`. *(Superseded by AC-26.10 to AC-26.13, slice 27: a future end date is allowed and takes effect on that date.)*
- **AC-03.33** (CONFIRMED by the human 2026-12-04, robustness cycle 3b) Given another employee, or a candidate that is not `Rejected` other than this employee's own source candidate, with the same email (case-insensitive, trimmed), When the admin changes an employee's email to it, Then `409` under `errors.email` and nothing changes. Saving with the email unchanged is not a conflict; two simultaneous changes to one email give one success and one `409`. Email uniqueness checks are indexed lookups (keyed HMAC fingerprint of the normalized email), never a scan that decrypts every row. *(Superseded in part by AC-26.9, slice 26: an address held only by `Inactive` employees or by an activated candidate is free.)*

### Gaps
- **GAP-03.1** (Medium) **Scheduled: robustness cycle.** Deactivating a site with active assignments is unguarded (`SetSiteActive.cs`, `Site.cs`); those assignments stay active. Same as GAP-01.2; the rule is undecided.
- **GAP-03.2** (Medium) **Scheduled: robustness cycle.** An unknown `siteId` on assign returns `409` instead of `404` / `400`, inconsistent with the other not-found answers.
- **GAP-03.3** (Medium) **Scheduled: robustness cycle.** No date cross-checks: an assignment may start in the far future, before the employee's start date, or end in the future (`AssignSite.cs`).
- **GAP-03.4** (Low) The employees list is unpaginated (`ListEmployeesHandler.cs`).
- **GAP-03.5** (Low) Profile edits are last-write-wins (documented decision); a stale form silently overwrites another admin's change. Roadmap: `xmin` from Slice 04.
- **GAP-03.6** (Low) Employee `StartDate` has no server rule (future dates or before date of birth allowed).
- **GAP-03.7** (Low) `ProfileUpdated` does not say which fields changed (deliberate, no PII); no audit of document downloads.
- **GAP-03.8** (Low) The 10 MB, empty-file and file-name rules are not tested at the employee endpoint.
- **GAP-03.9** (Low) E2E covers only the assignment journey, not profile edit, document upload or error paths.
- **GAP-03.10** (Low) An ended assignment cannot be corrected (wrong end date) or reopened; re-assigning creates a new row.
- **GAP-03.11** (Low) The slice doc says "filter by `LifecycleStatus`", the API parameter is `lifecycleStatus` while the plan said `status`; align the wording.
