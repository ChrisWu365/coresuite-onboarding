# Slice 04: Employment Contract Management & Email Workflow

## Goal
Manage employment contract PDFs, email delivery to employees, status tracking, and signed contract archival.

## Scope
1. **Email Service Abstraction**:
   - Define `IEmailService` (`SendEmailAsync` with attachment support) in `SharedKernel`; implement SMTP provider in `Infrastructure` (configured via environment variables, logged/mocked cleanly in tests).
2. **Contract Lifecycle (`Stateless`)**:
   - Create `Contract` entity (`Id`, `EmployeeId`, `Title`, `Status`, `UnsignedDocumentId`, `SignedDocumentId`, `SentAt`, `SignedAt`, `ExpiresAt`).
   - States: `Draft` -> `ReadyToSend` -> `Sent` -> `Signed` (plus `Cancelled` / `Expired` transitions).
3. **Admin Contract Workflow & UI**:
   - Upload unsigned contract PDF (`DocumentType = EmploymentContract`) -> creates `Contract` in `Draft` / `ReadyToSend`.
   - **Send Contract**: Transitions to `Sent`, stamps `SentAt` (UTC), sends email to employee via `IEmailService`, and writes `AuditLog`.
   - **Upload Signed Contract**: Admin uploads signed PDF (`DocumentType = SignedContract`), transitions `Contract` to `Signed`, stamps `SignedAt` (UTC), and writes `AuditLog`.
   - Multiple contracts per employee supported over time (e.g., renewals/amendments).

## Key Verification Requirements
- **State Machine Test**: Cannot transition to `Sent` without an `UnsignedDocumentId`; cannot transition to `Signed` without a `SignedDocumentId`; `Signed` contracts cannot revert to `Draft`.
- **Integration Test (Testcontainers)**: Upload unsigned PDF -> send contract (verify `IEmailService` called once) -> upload signed PDF -> verify `AuditLog` entries and secure PDF download.
