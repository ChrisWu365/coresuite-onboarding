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
