# Slice 06: Employee Lifecycle Gate, Offboarding & Admin Dashboard

## Goal
Enforce onboarding completion rules before activating employees, support non-destructive offboarding, and provide an actionable Admin dashboard.

## Scope
1. **Employee Lifecycle State Machine (`Stateless`)**:
   - States: `OnboardingInProgress` -> `Active` -> `OffboardingInProgress` -> `Inactive`.
   - **Activation Guard**: Transitioning `OnboardingInProgress` -> `Active` enforces guard clauses:
     1. Employee has at least one `Contract` in `Signed` status.
     2. Employee has zero `Pending` mandatory `HSAcknowledgement` records.
     *(Allow explicit Admin override ONLY if a mandatory `OverrideReason` is provided and recorded in `AuditLog`.)*
2. **Employee Offboarding Workflow**:
   - Admin initiates offboarding (`Active` -> `OffboardingInProgress`) with `OffboardingDate` and notes.
   - Admin completes offboarding (`OffboardingInProgress` -> `Inactive`):
     - Automatically closes all active `EmployeeSite` assignments (`EndDate = OffboardingDate`, `IsActive = false`).
     - Preserves all `Employee`, `Document`, `Contract`, `HSAcknowledgement`, and `AuditLog` records (strictly NO hard deletes).
3. **Admin Operational Dashboard**:
   - Summary cards & actionable lists on the home screen:
     - Candidates awaiting review (`Submitted` / `PendingReview`).
     - Employees in `OnboardingInProgress` with visual badges showing missing items (e.g., `Contract: Sent`, `H&S: 1 Pending`, `Sites: 0`).
     - Active headcount per Site.
     - Recent `AuditLog` activity feed.

## Key Verification Requirements
- **State Machine & Property Test (CsCheck)**: Verify activation fails across randomized combinations of missing contracts or pending H&S acknowledgements unless an explicit override reason is supplied.
- **Integration Test (Testcontainers)**: Full lifecycle test: Onboard employee -> fail activation -> sign contract & acknowledge H&S -> activate -> assign 2 sites -> offboard to `Inactive` -> verify sites deactivated and all historical records remain queryable.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-04). Tests reference these IDs (`docs/rules/03-verification.md` §6).

Decisions (human): offboarding may start from `OnboardingInProgress` too, for a hire who withdraws before starting. H&S compliance counts only each mandatory document's current version (Slice 05).

### Activation
- **AC-06.1** Given an `OnboardingInProgress` employee with at least one `Signed` contract and no `Pending` acknowledgement for the current version of any active mandatory H&S document, When the admin activates them, Then `LifecycleStatus` becomes `Active` and `AuditLog` `EmployeeActivated` is written.
- **AC-06.2** Given no `Signed` contract, or at least one `Pending` mandatory acknowledgement, When activating without an override, Then `409` listing every missing item (e.g. "No signed contract", "H&S: 1 pending") and the status is unchanged. Property test (CsCheck, ≥ 1,000 cases) over random combinations of contract statuses and acknowledgement states.
- **AC-06.3** Given unmet guards and an `OverrideReason` (1-500 chars, not whitespace), When activating, Then `Active` is set and the audit row stores the reason and the unmet items. A blank reason gives `400`.
- **AC-06.4** Given an employee not in `OnboardingInProgress`, When activating, Then `409` (Stateless rejects the trigger).
- **AC-06.5** Non-mandatory or inactive H&S documents never block activation; old-version `Pending` rows do not block once the current version is acknowledged.

### Offboarding
- **AC-06.6** Given an `Active` or `OnboardingInProgress` employee, When the admin starts offboarding with an `OffboardingDate` and optional notes (≤ 2000), Then the status becomes `OffboardingInProgress` and `AuditLog` `OffboardingStarted` stores the date (not the notes text if it may contain PII).
- **AC-06.7** Given an `OnboardingInProgress` employee (hired, never activated), When starting offboarding, Then it is allowed without the activation guards; the audit row records the from-status. Pending contracts (`ReadyToSend`, `Sent`) are not changed automatically: the admin cancels them explicitly.
- **AC-06.8** Given an `OffboardingInProgress` employee, When the admin completes offboarding, Then in one transaction the status becomes `Inactive`, `Employee.EndDate = OffboardingDate`, every active `EmployeeSite` gets `EndDate = OffboardingDate` (or its start date if later) and `IsActive = false`, and `AuditLog` rows are written for the employee and each ended assignment.
- **AC-06.9** After completion, all `Employee`, `Document`, `Contract`, `HSAcknowledgement`, `EmployeeSite` and `AuditLog` rows are still queryable (no hard deletes); the employee is listed under the `Inactive` filter.
- **AC-06.10** Given an `Inactive` employee, When assigning a site, uploading a contract or assigning H&S, Then `409`.
- **AC-06.11** Given an invalid transition (complete without start, start twice, reactivate an `Inactive` employee), Then `409` and no change.
- **AC-06.12** Given two admins complete offboarding at once, Then one succeeds and the other gets `409`; assignments are ended exactly once.

### Dashboard
- **AC-06.13** Given candidates in `Submitted` / `PendingReview`, When the admin opens the home page, Then a card shows their count and a list links to each candidate; with none, "No candidates awaiting review."
- **AC-06.14** Given `OnboardingInProgress` employees, Then each is listed with badges for missing items (`Contract: <latest status or None>`, `H&S: n Pending`, `Sites: n`); a fully ready employee shows "Ready to activate".
- **AC-06.15** Given active sites, Then active headcount per site (active assignments of `Active` employees) is shown, including sites with 0.
- **AC-06.16** Given audit activity, Then the latest 20 entries are shown newest first with actor, action and time (Pacific/Auckland), and no PII values.
- **AC-06.17** Each dashboard panel has its own loading, error (with Retry) and empty state; one failing panel does not blank the others.
- **AC-06.18** Given an unauthenticated or non-admin caller, When calling the dashboard or lifecycle endpoints, Then `401` / `403`.
