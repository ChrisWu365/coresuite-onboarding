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

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-04). Tests reference these IDs (`docs/rules/03-verification.md` §6).

Decisions: expiry is a lazy check on `ExpiresAt`, with no background job (human). A contract is created directly in `ReadyToSend` because the unsigned PDF is uploaded with it; `Draft` stays in the enum, but no MVP endpoint uses it (default, not asked, open to change).

### Contract creation
- **AC-04.1** Given an employee in `OnboardingInProgress` or `Active`, When the admin uploads a valid PDF (`%PDF-` signature, ≤ 10 MB) with a title (1-200 chars), Then a `Contract` is created in `ReadyToSend` with `UnsignedDocumentId` set to a new `EmploymentContracts` document, and an `AuditLog` `ContractCreated` row is written.
- **AC-04.2** Given a non-PDF file, an empty file, a file > 10 MB or a blank / too-long title, When uploading, Then `400` with field errors and no contract or document row is created.
- **AC-04.3** Given an employee in `OffboardingInProgress` or `Inactive`, When uploading a contract, Then `409` and nothing is created.
- **AC-04.4** Given an employee with an existing contract, When another contract is uploaded, Then both contracts exist and are listed newest first (renewals / amendments).
- **AC-04.5** Given an unknown employee id, When uploading, Then `404`.

### Send
- **AC-04.6** Given a `ReadyToSend` contract and an optional sign-by date `ExpiresAt` (a date after today, NZ time), When the admin sends it, Then `IEmailService.SendEmailAsync` is called exactly once to the employee's email with the unsigned PDF attached, the status becomes `Sent`, `SentAt` is stamped in UTC, and `AuditLog` `ContractSent` is written.
- **AC-04.7** Given the email provider fails, When sending, Then the response is `502` with a readable message, the contract stays `ReadyToSend`, `SentAt` stays empty, and no `ContractSent` audit row exists.
- **AC-04.8** Given a contract in `Sent`, `Signed`, `Cancelled` or `Expired`, When sending, Then `409` and no email is sent.
- **AC-04.9** Given a contract without `UnsignedDocumentId`, When the `Send` trigger fires, Then the state machine rejects it (domain test).

### Signed upload
- **AC-04.10** Given a `Sent` contract, When the admin uploads a valid signed PDF, Then a `SignedContracts` document is stored, `SignedDocumentId` and `SignedAt` (UTC) are set, the status becomes `Signed`, and `AuditLog` `ContractSigned` is written.
- **AC-04.11** Given a contract that is not `Sent`, When uploading a signed PDF, Then `409` and no document row or file remains (no orphan file in storage).
- **AC-04.12** Given a `Signed` contract, When any transition is attempted (`Draft`, `Cancel`, `Send`, `Expire`), Then the state machine rejects it; a signed contract is final.
- **AC-04.13** Uploading a signed PDF never changes `Employee.LifecycleStatus` (decoupled statuses, PRD invariant 2).

### Cancel and expire
- **AC-04.14** Given a `ReadyToSend` or `Sent` contract, When the admin cancels it, Then the status becomes `Cancelled` and `AuditLog` `ContractCancelled` is written; both PDFs stay downloadable.
- **AC-04.15** Given a `Sent` contract whose `ExpiresAt` has passed, When it is read or acted on, Then it is `Expired`: there is no background job; the state is derived on read and persisted on the next write with an `AuditLog` `ContractExpired`. A signed upload is rejected with `409`. `Expired` is final; the admin uploads and sends a new contract instead. A contract without `ExpiresAt` never expires.

### Read and download
- **AC-04.16** Given an employee with contracts, When the admin opens the employee page, Then each contract shows title, status, sent / signed dates (Pacific/Auckland) and download links; with none, an empty state "No contracts yet." is shown.
- **AC-04.17** Given a contract PDF, When the admin downloads it, Then it streams through the authenticated API with `Content-Disposition: attachment`; there is no public URL.
- **AC-04.18** Given an unauthenticated or non-admin caller, When calling any contract endpoint, Then `401` / `403`.
- **AC-04.19** Given two admins act on the same contract at once (send + cancel, or send + send), When both requests run, Then the row lock serialises them: the second request sees the status the first left (cancel after send succeeds and the contract ends `Cancelled`; send after cancel or after send gets `409`), and at most one email is sent. (Reworded at Human Gate 2 of cycle 2, 2026-12-05.)
