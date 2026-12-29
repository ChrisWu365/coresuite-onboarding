# Active Domain Pack: HR Onboarding & Compliance

1. **State Machine Enforcement**:
   - `Candidate.Status`, `Employee.LifecycleStatus`, and `Contract.Status` MUST be governed by `Stateless` state machines.
   - Example: An Employee cannot transition to `Active` unless guard clauses verify: (a) At least one `Signed` Contract exists, and (b) All mandatory `HSDocument` versions are `Acknowledged` (or Admin explicitly overrides with audit reason).
   - The spreadsheet import (slice 54) is such an override, for people who already work there: `Employee.Import` creates an employee without a candidate through its own trigger `Import`, only when the start date is today or earlier, and the `EmployeeImported` history entry carries the fixed reason. `Activate` and `Import` have opposite guards on `CandidateId`, so neither can stand in for the other.
2. **File Storage & Security**:
   - Abstract all file I/O behind `IFileStorageService` (`UploadAsync`, `GetStreamAsync`, `DeleteAsync`).
   - Never expose raw file paths or public static URLs for employee/candidate documents; serve files only through authenticated/authorized API endpoints.
3. **Candidate Token Access**:
   - Candidate submission links must use cryptographically random tokens with an expiration timestamp (`ExpiresAt` in UTC) and status guards (read-only once `Submitted` unless Admin sets `ChangesRequested`).
4. **H&S Acknowledgements**:
   - One acknowledgement row per `(employee, document, version)`; publishing a version never acknowledges anything, and acknowledging version n never satisfies n + 1.
   - A `Pending` row of an older version is superseded: computed on read (never stored), hidden from the employee link, refused with `409 superseded`, shown as "Superseded" to the admin.
   - Employee eligibility for assignments, link emails and the link is the one set `HsAcknowledgement.AllowedStatuses()` (`OnboardingInProgress`, `Active`).
5. **Timezone & Audit**:
   - Store all timestamps in UTC (`timestamptz`). Display in `Pacific/Auckland` on the frontend.
   - Every state transition on Candidate, Employee, Contract, and HSAcknowledgement must write an entry to `AuditLog`.
6. **Retention**: before changing anything that deletes, exports or keeps personal data, read [data-retention.md](reference/data-retention.md): how long each record is kept, and that the company, not CoreSuite, must keep it (not checked by a lawyer).
