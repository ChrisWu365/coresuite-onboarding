# Slice 02: Candidate Submission, Review & Employee Conversion

## Goal
Enable external candidates to submit onboarding info/documents via a secure link, and allow Admins to review and convert approved candidates into Employee records.

## Scope
1. **Admin Initiates Link**:
   - Admin creates a `Candidate` (`FullName`, `Email`, `PositionTitle`) -> generates a cryptographically random `SubmissionToken` (`ExpiresAt = UTC + 7 days`, status = `Draft`).
2. **Candidate Public Portal (Token-Auth)**:
   - Unauthenticated endpoints `/api/public/candidates/{token}`:
     - `GET`: Retrieve candidate form state (returns `403/404` if expired or already `Submitted`/`Approved`/`Rejected`).
     - `POST /documents`: Upload supporting files tagged with `DocumentType`.
     - `POST /submit`: Validate required personal/emergency contact fields and transition status (`Draft` or `ChangesRequested` -> `Submitted`).
3. **Admin Review & Conversion**:
   - Admin endpoints & UI queue to inspect candidate details/files and trigger `Stateless` transitions: `Submitted` -> `PendingReview` -> `ChangesRequested` | `Approved` | `Rejected`.
   - **Convert to Employee**: Available ONLY when status is `Approved`. Atomically creates an `Employee` record (`OnboardingInProgress`), links existing candidate `Document` records to the new `EmployeeId`, sets `ConvertedEmployeeId` on `Candidate`, and logs to `AuditLog`.

## Key Verification Requirements
- **State Machine Test**: Reject conversion if Candidate status != `Approved`; prevent duplicate conversion (idempotency check).
- **Security Test**: Expired token or invalid token is rejected; candidate cannot access any other candidate's token or documents.
- **Integration Test (Testcontainers)**: Link creation -> public file upload & submission -> Admin review -> conversion to Employee with documents preserved.
