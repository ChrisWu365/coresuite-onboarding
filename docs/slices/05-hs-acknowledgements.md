# Slice 05: Health & Safety (H&S) Documents & Versioned Acknowledgements

## Goal
Manage versioned Health & Safety documents, assign them to employees, and track explicit employee acknowledgement per document version.

## Scope
1. **H&S Document & Versioning (`HSDocument`)**:
   - Create `HSDocument` entity (`Id`, `Title`, `Description`, `Version` [int, starts at 1], `DocumentId`, `IsMandatory`, `IsActive`).
   - Admin endpoints & UI to upload a new H&S document (v1) or publish a **New Version** (increments `Version`, links new PDF `DocumentId`).
2. **Acknowledgement Tracking (`HSAcknowledgement`)**:
   - Entity: `(Id, EmployeeId, HSDocumentId, DocumentVersion, Status [Pending/Acknowledged], AssignedAt, AcknowledgedAt, AcknowledgedByUserId)`.
   - Admin can assign an H&S document version to selected employees (or all `OnboardingInProgress`/`Active` employees).
   - Publishing a new version creates new `Pending` `HSAcknowledgement` records for target employees without altering historical acknowledgements of prior versions.
3. **Employee Acknowledgement Portal / Action**:
   - Provide a lightweight authenticated Employee view (or secure token link) where the employee can download/read the assigned H&S PDF and click **"I have read and acknowledge"** -> updates status to `Acknowledged` with UTC timestamp and `AuditLog`.

## Key Verification Requirements
- **Domain Invariant Test**: Uploading an `HSDocument` NEVER automatically sets `HSAcknowledgement.Status = Acknowledged`; acknowledging v1 does NOT satisfy v2 requirements.
- **Integration Test (Testcontainers)**: Publish v1 -> assign to employee -> employee acknowledges v1 -> publish v2 -> verify employee has 1 `Acknowledged` (v1) and 1 `Pending` (v2).

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-04). Tests reference these IDs (`docs/rules/03-verification.md` §6).

Decisions (human): employees acknowledge through an emailed token link, with no employee accounts. Publishing a new version re-targets the prior version's assignees automatically, and only the current version counts for compliance.

### H&S documents and versions
- **AC-05.1** Given a valid PDF (≤ 10 MB, `%PDF-`), a title (1-200 chars), an optional description (≤ 2000) and `IsMandatory`, When the admin uploads a new H&S document, Then an `HSDocument` with `Version = 1`, `IsActive = true` and an `HsDocs` document is created, with `AuditLog` `HsDocumentPublished`.
- **AC-05.2** Given an active H&S document at version n, When the admin publishes a new version with a new PDF, Then `Version` becomes n + 1, `DocumentId` points to the new PDF, the old PDF stays downloadable as version n, and `AuditLog` records the version.
- **AC-05.3** Given invalid input (non-PDF, > 10 MB, blank title), When uploading or publishing, Then `400` and the version does not change.
- **AC-05.4** Given two admins publish a new version of the same document at once, When both run, Then versions stay strictly sequential (n + 1, n + 2) or one gets `409`; no duplicate version number exists (unique `(HSDocumentId, Version)`).
- **AC-05.19** (added at Human Gate 1b, 2026-12-05) Given an H&S document, When the admin deactivates it, Then `IsActive = false`, assigning and publishing a new version return `409`, and existing acknowledgements are unchanged; reactivating restores both actions. Both write `AuditLog`.
- **AC-05.5** Uploading or publishing an H&S document never sets any acknowledgement to `Acknowledged` (PRD invariant 2).

### Assignment
- **AC-05.6** Given an H&S document and selected employees in `OnboardingInProgress` / `Active`, When the admin assigns the current version, Then one `Pending` acknowledgement per employee is created for `(employee, document, current version)` with `AssignedAt` in UTC.
- **AC-05.7** Given an employee already holding a row for that document version, When assigning again, Then no duplicate row is created (idempotent, unique `(EmployeeId, HSDocumentId, DocumentVersion)`).
- **AC-05.8** Given "assign to all", When assigning, Then every `OnboardingInProgress` and `Active` employee gets a row; `OffboardingInProgress` / `Inactive` employees get none.
- **AC-05.9** Given employees assigned to version n, When version n + 1 is published, Then each of them (still `OnboardingInProgress` / `Active`) gets a new `Pending` row for n + 1, and their version-n rows are unchanged (acknowledged stays acknowledged with its timestamp).
- **AC-05.10** Given an inactive H&S document, When assigning, Then `409`.

### Acknowledgement
- **AC-05.11** (revised at Human Gate 1b of cycle 3a, 2026-12-05: email outbox) Given new `Pending` acknowledgements for an employee, When they are created, Then an H&S link email job for that employee is queued in the same transaction (at most one pending job per employee). A background sender issues a fresh link when it sends (32 random bytes, only the SHA-256 stored, 7-day expiry like the candidate link; the employee's previous link stops working) and emails it through `IEmailSender`. A failed send is retried with back-off; after the last attempt the job is `Failed`. Queuing never fails or slows the assignment. The admin can regenerate the link (returned for copying, invalidating the old one) or queue a new link email.
- **AC-05.21** (added at Human Gate 1b of cycle 3a, 2026-12-05) Given queued emails, When the admin opens the Email outbox page, Then each job shows kind, recipient employee, status (`Pending` / `Sent` / `Failed` / `Cancelled`, the last added at Human Gate 1b of cycle 3e, 2026-12-06), attempts, last error (a sentence with the cause, never an exception name or personal data; changed after the human's bug list, 2027-01-01; wording decided by the agent) and dates, filterable by status; a `Failed` job can be retried (back to `Pending`, attempts reset); retrying a job that is not `Failed` returns `409`. Non-admin callers get `401` / `403`. The list is paged (50 per page, newest first, with the total count). Retrying a `Failed` job while the same employee already has a `Pending` job of the same kind returns `409 email_already_pending` and the job stays `Failed` (added at Human Gate 1b of cycle 3c, 2026-12-06).
- **AC-05.22** (added at Human Gate 1b of cycle 3c, 2026-12-06) Given `Failed` jobs, When the admin clicks "Retry all failed", Then every `Failed` job goes back to `Pending` (attempts reset, due now) through the state machine with one audit row each, except where the employee already has a `Pending` job of that kind or a newer `Failed` job of that kind is retried in the same run (those stay `Failed` and are counted as skipped); the response reports retried and skipped counts. With no `Failed` jobs it returns zero counts. Non-admin callers get `401` / `403`.
- **AC-05.23** (added at Human Gate 1b of cycle 3e, 2026-12-06) Given an employee with `Pending` or `Failed` H&S link email jobs, When the admin copies a new link, Then in the same transaction each of those jobs becomes `Cancelled` through the state machine with one `AuditLog` `HsLinkEmailCancelled` row each (actor = the admin, detail = the job id), so the copied link stays the employee's working link; `Sent` jobs are unchanged. A job being sent at that moment is waited for, not skipped: if it is sent, the copied link (issued after it) replaces the emailed one. `Cancelled` is final: retrying it returns `409`, and "Retry all failed" never picks it up. A later assignment or publish still queues a new link email (AC-05.11).
- **AC-05.11a** Given a valid link, When the employee opens it, Then they see only their own `Pending` and `Acknowledged` items, can download each exact version's PDF through the token endpoint, and see "I have read and acknowledge" on each pending item.
- **AC-05.12** Given the employee clicks "I have read and acknowledge", Then status becomes `Acknowledged`, `AcknowledgedAt` is stamped in UTC, the actor is recorded as the employee via the link (`AcknowledgedByUserId` empty, a fixed "employee link" actor in the audit), and `AuditLog` `HsAcknowledged` is written.
- **AC-05.13** Given an acknowledgement already `Acknowledged`, When acknowledging again, Then the response is idempotent (no second timestamp, no second audit row).
- **AC-05.14** Given an employee acknowledged v1 and v2 is published, When checking compliance, Then v2 is `Pending`: acknowledging v1 never satisfies v2.
- **AC-05.20** (added at Human Gate 1b, 2026-12-05) Given a `Pending` acknowledgement for a version older than the document's current version (superseded), Then the employee link does not show it, acknowledging it returns `409` with `superseded`, and the admin's employee view shows it as "Superseded".
- **AC-05.15** Given someone else's acknowledgement id, an invalid or expired link, When accessing or acknowledging, Then `404` (unknown) or `403` with `reason=expired` (expired), and nothing about the document or employee is revealed. An `OffboardingInProgress` / `Inactive` employee's link is locked (`403`).
- **AC-05.16** Given an unauthenticated or non-admin caller, When calling admin H&S endpoints, Then `401` / `403`.

### Views
- **AC-05.17** Given the employee page, Then an H&S section lists each assigned document with version, status and acknowledged date (Pacific/Auckland); with none, "No H&S documents assigned."
- **AC-05.18** Given the H&S document list, Then each document shows current version, mandatory flag and pending / acknowledged counts for the current version; with none, an empty state.
