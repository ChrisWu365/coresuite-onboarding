# Data model

PostgreSQL 16 with two schemas:
- `identity`: the stock ASP.NET Core Identity and OpenIddict tables.
- `hr`: 19 domain entities.

The schema is managed by EF Core migrations, one set per module, applied automatically when the API starts.

Conventions:
- Every foreign key is `ON DELETE RESTRICT`, so nothing is cascade-deleted.
- Ids are UUID v7 generated in code.
- Auditable entities carry `created_at/by` and `updated_at/by`, stamped by an EF interceptor.
- HR tables do not reference Identity users by foreign key. The actor is stored as text.

## Entities and relationships

```mermaid
erDiagram
    CANDIDATE ||--o| EMPLOYEE : "activated into"
    CANDIDATE }o--o| CONTRACT_TEMPLATE_VERSION : "locked at invite"
    CONTRACT_TEMPLATE ||--|{ CONTRACT_TEMPLATE_VERSION : "versions"
    CANDIDATE ||--o{ CANDIDATE_HS_VERSION : "locked H&S versions"
    HS_DOCUMENT_VERSION ||--o{ CANDIDATE_HS_VERSION : "completed by"
    CANDIDATE ||--o| HS_INDUCTION : "signed declaration"
    HS_DOCUMENT ||--|{ HS_DOCUMENT_VERSION : "versions + quiz"
    EMPLOYEE ||--o{ HS_ACKNOWLEDGEMENT : "acknowledges"
    HS_DOCUMENT ||--o{ HS_ACKNOWLEDGEMENT : "per version"
    EMPLOYEE ||--o{ EMPLOYEE_SITE : "assigned"
    SITE ||--o{ EMPLOYEE_SITE : "hosts"
    DOCUMENT_TYPE ||--o{ DOCUMENT : "classifies"
    CANDIDATE ||--o{ DOCUMENT : "uploads"
    EMPLOYEE ||--o{ DOCUMENT : "owns after activation"
    CANDIDATE ||--o{ CONTRACT : "agreement"
    EMPLOYEE ||--o{ CONTRACT : "contracts"
    CONTRACT }o--|| DOCUMENT : "unsigned PDF"
    CONTRACT }o--o| DOCUMENT : "signed PDF"
    CONTRACT ||--o| CONTRACT_SIGNATURE : "e-signature evidence"
```

Not drawn: `EmailTemplate`, `EmailOutboxItem`, `HsLink` (one per employee) and `AuditLog` (polymorphic `entity_id` with no foreign key).

| Entity | Purpose | Notable constraints |
|---|---|---|
| `Candidate` | An invited person and their onboarding submission | Unique `token_hash`. Email blind index (`email_fingerprint`). Locked to one contract template version. |
| `CandidateHsVersion` | The H&S versions locked at invite time, with quiz attempts and completion | Composite key (candidate, version). Completion time and method are set together or not at all. |
| `HsInduction` | Immutable evidence of the signed H&S declaration | One per candidate; holds the SHA-256 of the acknowledgement PDF |
| `Employee` | A hired worker, created only by activating a candidate | Unique `candidate_id`, so at most one employee per candidate. Unique email fingerprint. |
| `EmployeeSite` | The employee-to-site many-to-many relationship, with `role_at_site`, `start_date`, `end_date` and `is_active` | Partial unique index: one active row per (employee, site). Checks keep `is_active = (end_date IS NULL)` and `end_date >= start_date`. |
| `Site` | A work location | Case-insensitive unique name |
| `Document` / `DocumentType` | Metadata of one stored file, and its classification (ID, right to work, qualifications, contracts, H&S, templates and others) | Unique storage key. One document per type per candidate; a re-upload replaces it. |
| `Contract` | An employment agreement with unsigned and signed PDFs | Belongs to an employee, a candidate, or both. `Signed` requires the signed document and the time. |
| `ContractSignature` | Immutable e-signature evidence: IP address, user agent, consent, method, typed name, hashes of the unsigned and signed PDFs | One per contract. `consent_given` must be true. |
| `ContractTemplate` / `ContractTemplateVersion` | A Word template and its append-only versions | Unique (template, version) |
| `HsDocument` / `HsDocumentVersion` | An H&S document and its append-only versions. A PDF per version, plus a quiz stored as `jsonb`. | A mandatory document must have a quiz of 3 to 5 questions, each with exactly one correct answer |
| `HsAcknowledgement` | One employee's duty to acknowledge one document version | Unique (employee, document, version) |
| `EmailTemplate` | Editable wording for each email the system sends | Optimistic concurrency on PostgreSQL's `xmin` |
| `EmailOutboxItem` | A queued background email (H&S link, onboarding complete) | At most one pending job per kind and person. No address is stored; the recipient is looked up when the email is sent. |
| `AuditLog` | Append-only history of transitions, approvals, uploads and template changes | Actor, from and to status, reason, time |

### Employee lifecycle and history

- An employee exists only after activation, a single idempotent transaction that:
  - copies the profile and payroll fields;
  - re-points the candidate's documents and contracts to the employee (keeping the `candidate_id`);
  - turns completed H&S inductions into acknowledgement rows.
- The candidate record keeps the original submission as evidence.
- Site assignments are never updated in place. Ending one sets `end_date` and `is_active = false`; reassigning the same person to the same site creates a new row.
- Offboarding ends every active assignment and sets the employee's end date. Nothing is hard-deleted, which keeps employment records for the six years the Employment Relations Act requires.

## State machines

Statuses change only through these transitions, which use the Stateless library. Direct writes to a `Status` property are not used.

**Candidate (onboarding).** `Draft` is never stored.

```mermaid
stateDiagram-v2
    [*] --> Invited
    Invited --> DetailsSubmitted: submit
    DetailsSubmitted --> PendingReview: needs review
    DetailsSubmitted --> ContractReady: agreement generated
    PendingReview --> ContractReady: approve
    PendingReview --> Invited: request changes
    PendingReview --> Rejected: reject
    ContractReady --> ContractSigned: sign agreement
    ContractSigned --> ReadyForActivation: complete H&S induction
    ReadyForActivation --> Active: activate worker
    Active --> [*]
    Rejected --> [*]
```

**Employee:** `OnboardingInProgress → Active → OffboardingInProgress → Inactive`. Offboarding can also start from `OnboardingInProgress`.

**Contract:**
- `ReadyToSend → Sent → Signed`.
- `Cancelled` from `ReadyToSend` or `Sent`.
- `Expired` from `Sent`, once the expiry date has passed.
- Expiry is applied lazily: the status reads as expired at once, and is stored on the next change to the contract. No scheduled job runs it.
- A `Draft` state exists in the enum but nothing uses it.

**H&S acknowledgement:** `Pending → Acknowledged`.

**Email outbox item:**
- `Pending → Sent`.
- A failed attempt retries with back-off of 1, 5, 15 and 60 minutes. The 5th failure moves the item to `Failed`.
- An admin retry moves `Failed → Pending`.
- `Cancelled` from `Pending` or `Failed`.

## Sensitive fields

Personal and payroll fields are stored as AES-256-GCM ciphertext. The list of fields and how the encryption works are in [SECURITY.md](SECURITY.md#data-protection).
