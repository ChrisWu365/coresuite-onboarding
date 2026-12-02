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
