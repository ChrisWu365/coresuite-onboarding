# HRMS Project — Phase 1 Business Baseline (Distilled)

## 1. Product Goal & Scope
- **Goal**: Internal Employee Onboarding & Offboarding Management System for a single NZ business (Phase 1 MVP).
- **Users**:
  - **Administrator**: Full operational control (candidates, employees, documents, contracts, H&S, sites, offboarding).
  - **Candidate**: External access via unique, expiring token link (no login account required) to submit info & upload docs.
  - **Employee**: Minimal self-service access (or Admin-recorded acknowledgement in MVP—confirm per slice) to view/acknowledge H&S docs.
- **Explicitly Out of Scope (Phase 1)**: Multi-tenancy, e-signatures, auto contract generation, Xero/Payroll integration, SMS, Client/Site external portal.

---

## 2. Core Domain Model (8 Entities)
1. **Candidate**: External applicant (`Draft`, `Submitted`, `PendingReview`, `ChangesRequested`, `Approved`, `Rejected`).
2. **Employee**: Converted from an `Approved` Candidate (`OnboardingInProgress`, `Active`, `OffboardingInProgress`, `Inactive`). Links 1:1 back to `CandidateId` (avoid duplicating raw submission history).
3. **Site**: Physical work location (`Id`, `Name`, `Address`, `IsActive`).
4. **EmployeeSite**: Explicit Many-to-Many join entity (`EmployeeId`, `SiteId`, `StartDate`, `EndDate`, `RoleAtSite`, `IsActive`).
5. **Document & DocumentType**: Polymorphic or explicit FK links to `Candidate`, `Employee`, `Contract`, or `HSDocument`. Metadata stored in DB; binary files stored via `IFileStorageService` (local volume in Docker, swappable to S3/R2).
6. **Contract**: Employment contract PDF lifecycle (`Draft`, `ReadyToSend`, `Sent`, `Signed`, `Cancelled`, `Expired`). Stores unsigned PDF ref + signed PDF ref.
7. **HSDocument**: Health & Safety policy document with explicit `Version` number.
8. **HSAcknowledgement**: Tracks `(EmployeeId, HSDocumentId, DocumentVersion, Status [Pending/Acknowledged], AcknowledgedAt)`.
9. **AuditLog**: Records critical state transitions, approvals, and document uploads.

---

## 3. Non-Negotiable Business Invariants
1. **Manual Gate on Conversion**: Candidate submission NEVER auto-creates an active Employee; requires explicit Admin `Approve` + `Convert` action (idempotent: 1 Candidate -> max 1 Employee).
2. **Decoupled Statuses**: `Employee.LifecycleStatus`, `Contract.Status`, and `HSAcknowledgement.Status` MUST remain separate entities/fields. Uploading a file NEVER auto-marks it as signed or acknowledged.
3. **Version-Strict H&S**: Updating an `HSDocument` increments its version and requires a new `HSAcknowledgement` record; prior acknowledgements remain tied to the older version.
4. **Many-to-Many Sites**: Never put a single `SiteId` on `Employee`. Always use `EmployeeSite` and retain historical rows.
5. **No Hard Deletes on Offboarding**: Offboarding transitions Employee to `Inactive`, sets `EndDate`, deactivates active `EmployeeSite` rows, and preserves all historical records.

---

## 4. Email Delivery (added 2026-12-06)
Outgoing email (candidate submission links, contract PDFs, H&S acknowledgement links) is sent through the Resend email API instead of SMTP, for production reliability, speed, and per-message delivery tracking (in the Resend dashboard). Email stays optional: without a Resend API key the application runs with email switched off, as today without an SMTP host.

---

## 5. Email Template Management (added 2026-12-06)
Admins edit the wording of the emails the application sends without a code change. Predefined templates ship with the product (employee onboarding invitation, employee notification, and a default template); each one is edited in the admin UI, can be previewed, and can be reset to its predefined wording.

---

## 6. Managed Deployment Secrets (added 2026-12-06)
Production runtime settings and secrets (domain, database password, initial admin account, data encryption key, Resend email settings) are managed in one place, GitHub Environment secrets, and written to the server by the deploy pipeline, instead of being edited by hand on the VPS. The server can then be rebuilt from the repository and GitHub alone, secret changes are audited, and rotating a value is a redeploy. Secret values never appear in logs, command lines or the repository.
