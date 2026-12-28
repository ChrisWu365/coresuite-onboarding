# Golden Sample: Employees → Site Assignments

Read this before creating a new slice or feature area. Copy the pattern from the file named for each concern instead of reading the whole slice. Paths are relative to `backend/src/Modules/CoreSuite.Modules.Hr/`, `backend/tests/` and `frontend/`.

## Backend

| Concern | File | What to copy |
|---|---|---|
| Entity with guard methods | `Employees/EmployeeSite.cs` | Private setters, `Create` / `End` validate and throw `DomainException(error)`; errors as `static readonly Error` on the entity |
| Mapping and constraints | `Employees/EmployeeSiteConfiguration.cs` | snake_case columns, the partial unique index named by a constant (`UniqueActiveIndex`) |
| Request, validator, handler in one slice | `Features/Employees/AssignSite/AssignSite.cs` | `[property: JsonRequired]` value types, `AbstractValidator`, handler returning `Result<T>` |
| Row locks and lock order | `Employees/EmployeeLocks.cs`, `Sites/SiteLocks.cs` | `FromSql … FOR UPDATE` / `FOR SHARE` extensions; employee → site → assignment |
| Unique-index race catch | `Features/Employees/AssignSite/AssignSite.cs` | `catch (DbUpdateException) when` `UniqueViolation` + `ConstraintName` |
| Audit row in the same save | `Auditing/AuditLog.cs` (`AddEmployeeAction`) | Audit added before the one `SaveChangesAsync`; commit with `CancellationToken.None` |
| Error catalogue | `Features/Employees/EmployeeSiteResponse.cs` (`EmployeeSiteErrors`) | NotFound / Conflict / Validation entries with fields |
| Controller action | `Features/Employees/EmployeesController.cs` (`AssignSite`, `EndAssignment`) | Handler from `[FromServices]`, `ToActionResult` / `ToCreatedResult`, no mapping of its own |
| Tenant of the request | `CoreSuite.SharedKernel/TenantAccessAttribute.cs` | Nothing to do in a slice: `AdminControllerBase` and `PublicControllerBase` declare it, the middleware checks it |
| Permission of the endpoint | `Features/Sites/SitesController.cs` | `[RequirePermission(PermissionKey.X)]` on each action: `read` for reads, `manage` for changes |
| Tenant of the data | `Employees/EmployeeSiteConfiguration.cs`, `Sites/SiteLocks.cs` | `.IsTenantOwned()` in the configuration; row-level security and the policy in the migration (`Slice30RowLevelSecurity`); `tenant_id = {db.RequiredTenantId()}` inside every raw SQL statement |
| "Today" rule | `Features/Employees/EndAssignment/EndAssignment.cs` | `WorkCalendar.Today(now)` for "end ≤ today" |

## Backend tests

| Concern | File |
|---|---|
| Entity unit tests | `CoreSuite.UnitTests/EmployeeSiteTests.cs` |
| Test kit | `CoreSuite.IntegrationTests/EmployeeSiteKit.cs` |
| 400 / 404 / 409 API tests | `CoreSuite.IntegrationTests/EmployeeSitesAssignTests.cs`, `EmployeeSitesEndTests.cs`, `EmployeeSitesDateTests.cs` (the last shows the `[Trait("AC", …)]` naming; new tests always carry it) |
| 401 / 403 | `CoreSuite.IntegrationTests/EmployeeSitesAuthorizationTests.cs` |
| Concurrency and lock tests | `CoreSuite.IntegrationTests/EmployeeSitesConcurrencyTests.cs` |
| Constraint and unique-catch tests | `CoreSuite.IntegrationTests/EmployeeSiteConstraintTests.cs` |

## Frontend

| Concern | File | What to copy |
|---|---|---|
| API module | `src/features/hr/assignments/assignments-api.ts` | Generated types only, errors thrown with `response.status` |
| Pure form dialog fed by the page | `src/features/hr/assignments/assign-site-dialog.tsx`, `end-assignment-dialog.tsx` | Data as props, Zod schema with the shared ISO date rule, server field errors shown on the form |
| Form helpers and invalidation | `src/features/hr/assignments/assignment-form-support.ts` | `showServerErrors`, `refreshAssignments` |
| Load / empty / error states with Retry | `src/features/hr/assignments/site-assignments.tsx` | Every query state rendered and tested |
| Cross-feature composition | `src/routes/app/employees/$employeeId.tsx`, `src/routes/app/sites/$siteId.tsx` | Render prop from the route file, no sibling-feature import |
| Shared query keys | `src/api/query-keys.ts` | `siteAssignmentsKey` |
| Component tests | `src/features/hr/assignments/*.test.tsx` | One test per state and per server error |
| E2E journey | `e2e/employees.spec.ts` | Uniquely named data, `{ exact: true }` for short texts |

## Secondary references (not the template)
- **`Stateless` workflows**: Candidates review / convert (`Candidates/Candidate.cs`, `Features/Candidates/CandidateReview.cs`). Older and larger; use it for state machines, guarded transitions and the lock → transition → audit → commit runner.
- **Transitions with a side effect**: Contracts (`Contracts/Contract.cs`, `Features/Contracts/SendContract/SendContract.cs`, `SignContract/SignContract.cs`, `ContractExpiry.cs`): lazy expiry, email under the row lock, signed file upload with no orphan file.
- **Area-shared queries**: `Features/Candidates/CandidateDetailQuery.cs` (several slices share it, none calls another slice's handler).
