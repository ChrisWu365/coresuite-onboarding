# Active Domain Pack: HR Onboarding & Compliance

1. **State Machine Enforcement**:
   - `Candidate.Status`, `Employee.LifecycleStatus`, and `Contract.Status` MUST be governed by `Stateless` state machines.
   - Example: An Employee cannot transition to `Active` unless guard clauses verify: (a) At least one `Signed` Contract exists, and (b) All mandatory `HSDocument` versions are `Acknowledged` (or Admin explicitly overrides with audit reason).
2. **File Storage & Security**:
   - Abstract all file I/O behind `IFileStorageService` (`UploadAsync`, `GetStreamAsync`, `DeleteAsync`).
   - Never expose raw file paths or public static URLs for employee/candidate documents; serve files only through authenticated/authorized API endpoints.
3. **Candidate Token Access**:
   - Candidate submission links must use cryptographically random tokens with an expiration timestamp (`ExpiresAt` in UTC) and status guards (read-only once `Submitted` unless Admin sets `ChangesRequested`).
4. **Timezone & Audit**:
   - Store all timestamps in UTC (`timestamptz`). Display in `Pacific/Auckland` on the frontend.
   - Every state transition on Candidate, Employee, Contract, and HSAcknowledgement must write an entry to `AuditLog`.
