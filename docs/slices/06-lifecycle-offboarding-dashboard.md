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
