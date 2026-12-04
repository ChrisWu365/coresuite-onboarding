# Approved Plan: Slice 02 (Candidate Submission, Review, Employee Conversion)

Status: APPROVED by human on 2026-12-03. Do not ask open questions; apply the decisions below.

Source spec: `docs/slices/02-candidate-flow.md`. Previous plan (read-only, full Slice 01 history): `docs/plans/2026-12-03-slice-01-auth-sites-storage.md`.

## Review cycles

Work is delivered in five review cycles. **Implement ONLY the cycle marked CURRENT.**

1. Cycle 1 — Backend: field encryption, `Candidate` + state machine, `AuditLog`, email sender, admin create / list / get / regenerate link  ✔ DONE (approved 2026-12-03, merged to `main`; see "Notes from cycle 1")
2. Cycle 2 — Backend: cycle 1 hardening, public token portal (get, upload, submit), document owner FKs, file encryption, admin document download, token security tests  ✔ DONE (approved 2026-12-03, merged to `main`; see "Notes from cycle 2")
3. Cycle 3 — Backend: review transitions, admin upload for a candidate, conversion to `Employee`, full-flow integration test  ✔ DONE (approved 2026-12-03, merged to `main`; see "Notes from cycle 3")
4. Cycle 4 — Frontend: admin Candidates list + detail, E2E  ✔ DONE (approved 2026-12-03, merged to `main`; see "Notes from cycle 4")
5. Cycle 5 — Frontend: public portal `/apply/$token`, E2E for the full journey  ✔ DONE (approved 2026-12-03, merged to `main`; see "Notes from cycle 5")

**Slice 02 is complete.** This plan is archived at `docs/plans/2026-12-03-slice-02-candidate-flow.md`. The next slice (Slice 03, Employees) needs a new Phase 1 plan approved by the human before any code.

Branch per cycle: `feat/slice-02-cycle-<n>`. After Human Gate 2 approval: commit, merge to `main`, push, watch the pipeline.

When cycle 5 is approved and merged, archive this file to `docs/plans/YYYY-MM-DD-slice-02-candidate-flow.md` and commit it with the final merge (AGENTS.md section 7, step 7).

Every turn: append the human's prompt and a ≤3-sentence response summary to `docs/interaction-log/YYYY-MM-DD.md` (AGENTS.md section 7, step 9); commit it with the next code commit.

Every cycle: add a row per agent run to "Agent usage log" at the end of this file (human request 2026-12-03).

The workflow rules trialled in cycle 3 (small runs, fresh context for audit fixes, gates run twice, auditor reads only) were committed with cycle 3 and stay in force; the comparison is under "Agent usage log".

## Fixed decisions (human, 2026-12-03)

- **Packages approved for this slice**: `Stateless`, `MailKit` (backend). Nothing else; all Slice 01 packages stay approved. Only reference a package in a project when the current cycle uses it.
- **Token**: 32 random bytes (`RandomNumberGenerator`), base64url. Only its SHA-256 hash (hex, `char(64)`) is stored. The link `{App:PublicUrl}/apply/{token}` is returned exactly once, by create and by "regenerate link". Expiry = now + 7 days (UTC).
- **Email is optional per send**: create and regenerate take `sendEmail: bool`. Sending is synchronous, plain text, behind `IEmailSender` (SharedKernel). If SMTP is not configured or the send throws, the operation still succeeds and the response says `emailSent: false`. The link is always in the response.
- **Uploads: PDF only**, verified by the `%PDF-` signature (not only extension / content type), max 10 MB, **at most one document per (candidate, document type)**; uploading the same type again replaces the old one (old file deleted from storage). A candidate may use only `CandidateDocs`, `IdDocs`, `Qualifications`, `Other`; an admin may use all seven types.
- **Documents are never mandatory**: submit, approve and convert work with zero documents.
- **Admin can upload documents for a candidate** from `Submitted` onward until conversion (cycle 3).
- **Encrypted at rest (AES-256-GCM, random 12-byte nonce per value)**: `email`, `date_of_birth`, `phone`, `address`, `emergency_contact_name`, `emergency_contact_phone`, `emergency_contact_relationship`, and (cycle 2) the uploaded files. `full_name` and `position_title` stay plain text.
- **No blind index** on `email` (asked by the human 2026-12-03; decided not needed): no feature does a server-side lookup by email. Email is not unique, the list endpoint returns decrypted rows and the UI filters client-side like the Sites page. Add an HMAC blind index only when a server-side exact-match lookup appears.
- **Encryption key**: config `App:DataEncryptionKey` (base64, 32 bytes), env `App__DataEncryptionKey`, supplied in Compose from `DATA_ENCRYPTION_KEY` in `.env`. Production fails fast when it is missing or not 32 bytes. Must not be required during the build-time OpenAPI export (`AuthSetup.IsOpenApiBuild`).
- No draft-save endpoint, no candidate document delete, no candidate download, no rate limiter, no Employees UI (Slice 03), no email other than the submission link.
- `Employee.LifecycleStatus` has only `OnboardingInProgress` in this slice; its Stateless machine arrives with its first transition in a later slice.

## Database schema (`hr` schema, `HrDbContext`)

```text
candidates                                   -- cycle 1
  id uuid PK (Guid.CreateVersion7)
  full_name varchar(200), position_title varchar(200)
  email text                                 -- ciphertext
  status varchar(30)                         -- enum CandidateStatus as string
  token_hash char(64) UNIQUE
  token_expires_at timestamptz
  date_of_birth text NULL                    -- ciphertext of ISO date
  phone text NULL, address text NULL         -- ciphertext
  emergency_contact_name text NULL, emergency_contact_phone text NULL,
  emergency_contact_relationship text NULL   -- ciphertext
  review_note varchar(1000) NULL             -- reason for ChangesRequested / Rejected
  submitted_at timestamptz NULL
  converted_employee_id uuid NULL            -- column in cycle 1; FK -> employees added in cycle 3
  audit columns (AuditableEntity)

audit_logs                                   -- cycle 1 (append-only, not AuditableEntity)
  id uuid PK, entity_type varchar(50), entity_id uuid
  action varchar(50), from_status varchar(30) NULL, to_status varchar(30) NULL
  reason varchar(1000) NULL
  actor varchar(100)                         -- token `sub`, or "candidate" for public endpoints
  occurred_at timestamptz
  index on (entity_type, entity_id)

documents (existing)                         -- cycle 2
  + candidate_id uuid NULL FK -> candidates, + employee_id uuid NULL (FK -> employees in cycle 3)
  + unique (candidate_id, document_type_id) where candidate_id is not null

employees                                    -- cycle 3 (minimal; Slice 03 adds profile fields)
  id uuid PK, candidate_id uuid UNIQUE FK -> candidates
  full_name varchar(200), email text (ciphertext), position_title varchar(200)
  lifecycle_status varchar(30)               -- OnboardingInProgress
  audit columns
```

Plain-text length limits validated before encryption: email 320, phone 50, address 500, emergency contact name 200 / phone 50 / relationship 100.

## State machine (`Stateless`, encapsulated in `Candidate`)

```text
Draft ──Submit──▶ Submitted ──StartReview──▶ PendingReview ──Approve──▶ Approved
  ▲                                              │  └──Reject(reason)──▶ Rejected
  └─ ChangesRequested ◀──RequestChanges(reason)──┘
     ChangesRequested ──Submit──▶ Submitted
```

- `Status` has a private setter; it changes only through entity methods that fire the machine. Invalid transition → domain exception → `409`.
- `Submit(fields, now)`: all six personal / emergency fields required; token must not be expired; sets `submitted_at`.
- `RequestChanges(reason)` / `Reject(reason)`: reason required (≤1000), stored in `review_note`.
- `RegenerateToken(now)`: allowed only in `Draft` / `ChangesRequested`; new hash + new expiry.
- `Convert` (cycle 3) is not a status change: allowed only when `Approved` and `converted_employee_id` is null; one transaction creates the `Employee`, sets `employee_id` on the candidate's documents (keeping `candidate_id`), sets `converted_employee_id`, writes the audit row. Second attempt → `409`; unique index on `employees.candidate_id` covers the race.
- **Every transition, creation, link regeneration, document upload and conversion writes an `audit_logs` row in the same `SaveChanges`.**

## API

Admin (`AdminControllerBase`; errors as in Slice 01: 400/409 `ValidationProblemDetails`, 404 `ProblemDetails`; invalid transition = 409):

| Cycle | Method | Route | Request | Response |
|---|---|---|---|---|
| 1 | POST | `/api/admin/candidates` | `{ fullName, email, positionTitle, sendEmail }` | `201 CandidateLinkResponse` |
| 1 | GET | `/api/admin/candidates?status=` | — | `200 CandidateSummary[]` (newest first) |
| 1 | GET | `/api/admin/candidates/{id}` | — | `200 CandidateDetail` |
| 1 | POST | `/api/admin/candidates/{id}/link` | `{ sendEmail }` | `200 CandidateLinkResponse`; `409` unless `Draft` / `ChangesRequested` |
| 3 | POST | `/api/admin/candidates/{id}/start-review` | — | `200 CandidateDetail` |
| 3 | POST | `/api/admin/candidates/{id}/request-changes` | `{ reason }` | `200 CandidateDetail` |
| 3 | POST | `/api/admin/candidates/{id}/approve` | — | `200 CandidateDetail` |
| 3 | POST | `/api/admin/candidates/{id}/reject` | `{ reason }` | `200 CandidateDetail` |
| 3 | POST | `/api/admin/candidates/{id}/documents` | multipart `file`, `documentTypeId` | `201 DocumentResponse` |
| 3 | POST | `/api/admin/candidates/{id}/convert` | — | `201 EmployeeResponse` |
| 2 | GET | `/api/admin/documents/{id}/content` | — | file stream; storage misses → `404` |

- `CandidateLinkResponse` = `{ candidate: CandidateSummary, submissionUrl, expiresAt, emailSent }`.
- `CandidateSummary` = `{ id, fullName, email, positionTitle, status, tokenExpiresAt, submittedAt, createdAt }`.
- `CandidateDetail` = summary + `{ dateOfBirth, phone, address, emergencyContactName, emergencyContactPhone, emergencyContactRelationship, reviewNote, convertedEmployeeId, updatedAt, history: [{ action, fromStatus, toStatus, reason, actor, occurredAt }] }`; `documents: DocumentResponse[]` is added in cycle 2.
- `status` values in JSON are the enum names as strings.

Public (anonymous, `api/public/candidates/{token}`, cycle 2): every query is scoped by the token hash.

| Method | Route | Request | Response |
|---|---|---|---|
| GET | `/{token}` | — | `200` form state + own documents (metadata only); `404` unknown token; `403` expired or status not `Draft` / `ChangesRequested` |
| POST | `/{token}/documents` | multipart `file`, `documentTypeId` | `201 DocumentResponse` |
| POST | `/{token}/submit` | six personal / emergency fields | `200`; `400` validation |

## Cycle 5 scope (DONE) — frontend only (public portal), plus browser E2E

Branch: `feat/slice-02-cycle-5`. Read "Fixed decisions", "API" (public table), "Notes from cycle 2" (public API: guard order, 403 `reason` = `expired` / `locked`, upload rules, submit response), **"Notes from cycle 4"** (reusable components, test helpers, E2E pitfalls) and the frontend bullet in "Environment facts". No backend change is expected; if the UI needs one, stop and report it. Simple, never quick-and-dirty. This is the last cycle: after approval and merge, archive this plan (see the top of this file).

### frontend-dev
The cycle is roughly 12-18 files: one delegation is enough unless the plan written before the first edit passes ~15 files, then split (a) route + form + submit, (b) documents + E2E.
- Regenerate the TypeScript API types first (`npm run generate-api`).
- Public route `/apply/$token`, outside the admin shell and **bypassing the root-route auth guard** in `routes/__root.tsx` (no sign-in redirect, no admin navigation, no admin API calls). Calls `GET /api/public/candidates/{token}` without an auth header (check how the generated client attaches the token; the public calls must not depend on a signed-in session).
- States: loading; `404` → "This link is not valid"; `403` with `reason: expired` → "This link has expired, ask HR for a new one"; `403` with `reason: locked` → "Your details have already been submitted"; network / other errors → generic message with retry.
- Form (editable when the GET succeeds): read-only name and position; the six fields (`dateOfBirth` date input, `phone`, `address`, `emergencyContactName`, `emergencyContactPhone`, `emergencyContactRelationship`) prefilled from the GET; the review note shown prominently when present (status `ChangesRequested`); link expiry shown. Client validation mirrors the server (required, lengths from "Database schema", date of birth in the past and not more than 120 years ago); server field errors from `errors.<field>[0]`; pending state on submit; a 403 on submit switches to the matching state above.
- After a successful submit (`{ status, submittedAt }`): a confirmation screen; the form is no longer shown (a reload then shows the "already submitted" state from the server).
- Documents: list of own documents (type, file name, size, uploaded at; metadata only, **no download**); upload with a type select restricted to the four candidate types (`CandidateDocs`, `IdDocs`, `Qualifications`, `Other`; reuse the cycle 4 `document-types.ts` constant, do not duplicate it), PDF only and ≤ 10 MB checked client-side, "uploading the same type replaces it" note, pending state, server errors shown. Documents are optional: submit works with zero.
- Tests: Vitest for the public API module, every portal state (404, expired, locked, generic error), form validation and server errors, submit success + confirmation, upload validation and success, and that no auth header / admin request is made. New-code coverage ≥ 80%.
- Playwright `e2e/apply.spec.ts` (or extend `candidates.spec.ts` if shorter): admin creates a candidate and reads the link; a **fresh, signed-out browser context** opens the link, uploads a PDF, fills the form, submits and sees the confirmation; reopening the link shows the "already submitted" state; admin starts review and requests changes with a reason; the candidate reopens the link, sees the review note and prefilled values, resubmits; admin starts review, approves, converts; history lists the steps. Also: an unknown token shows "not valid".
- Gates: `cd frontend && npm run type-check && npm run test && npm run build`.

### Main session
- `code-auditor` (reads only), re-run the gates once, then the browser E2E on the isolated stack, then Human Gate 2. Add the usage rows to "Agent usage log". After approval: merge, then archive this plan to `docs/plans/YYYY-MM-DD-slice-02-candidate-flow.md` with the final merge.

## Cycle 4 scope (DONE) — kept for reference

Branch: `feat/slice-02-cycle-4`. Read "Fixed decisions", "API" (admin table and the response shapes below it), **"Notes from cycle 3"** (errors, which action is legal when, history rows), the email / pending-state bullet in "Notes from cycle 1", and the frontend bullet in "Environment facts". No backend change is expected; if the UI needs one, stop and report it instead of working around it. Simple, never quick-and-dirty.

### frontend-dev
The cycle is about 20-25 files: split it in two delegations, each ending with green gates.

**(a) List + create**
- Regenerate the TypeScript API types from `backend/src/CoreSuite.Api/openapi.json` (never hand-write payload interfaces).
- Route `/candidates` + a navigation entry next to Sites. Feature folder `features/hr/candidates/`, following the Sites page patterns (`sites-api.ts`, `sites-page.tsx`, `sites-table.tsx`, `<HeaderAction>`, TanStack Table v9 `useTable`).
- Table: full name, email, position, status (badge), submitted at, created at; newest first as the API returns it. Status filter sent to the server (`?status=<EnumName>`); free-text filter client-side like Sites. A row opens the detail page.
- "New candidate" (header action) opens a form: full name, email, position title, "send the link by email" checkbox. Field errors from `errors.<field>[0]`. Show a pending state while the request runs (SMTP can take seconds).
- After create, show the submission link **once** with a copy button, its expiry, and whether the email was sent (`emailSent`); make clear the link cannot be shown again (only regenerated).

**(b) Detail + actions**
- Route `/candidates/$candidateId`: summary, the six personal / emergency fields, review note, converted-employee indicator, documents, history (oldest first; label `reason` per action as described in "Notes from cycle 3").
- Actions, shown only when legal (rules in "Notes from cycle 3"): start review; approve; request changes and reject (dialog with a required reason, ≤ 1000); regenerate link (same "send by email" option and one-time link display as create); convert to employee (confirmation dialog; afterwards show the converted state). A 409 shows `errors.status[0]` and refetches the candidate.
- Documents: list with type, file name, size, uploaded at; download through `GET /api/admin/documents/{id}/content` (authenticated request, then save the blob under the original file name); admin upload (PDF only, ≤ 10 MB checked client-side as well, document type select) when legal. There is no document-types endpoint: use one frontend constant for the seven fixed types (ids 1–7 in "Environment facts") with display labels. Uploading an existing type replaces it: say so in the UI.
- No Employees UI (Slice 03), no public portal (cycle 5).

**Tests**
- Vitest for the API module, table, forms / dialogs and the per-status action visibility (reuse `mockSignedInApi()`); new-code coverage ≥ 80%.
- Playwright `e2e/candidates.spec.ts` against the real stack: admin creates a candidate and sees the link; the candidate's submission is done through the public API with Playwright's `request` (token taken from the displayed link; the portal UI arrives in cycle 5); admin starts review, requests changes, (API resubmit), starts review, approves, uploads a PDF, downloads it, converts; the history shows the steps.
- Gates: `cd frontend && npm run type-check && npm run test && npm run build`.

### Main session
- `code-auditor` (reads only), re-run the frontend gates once, then the browser E2E on the isolated stack (recipe in "Environment facts"; needs `DATA_ENCRYPTION_KEY`), then Human Gate 2. Add the usage rows to "Agent usage log".

## Cycle 3 scope (DONE) — kept for reference

Branch: `feat/slice-02-cycle-3`. Read "Fixed decisions", "Database schema" (`employees`), "State machine" (incl. `Convert`), "API" (rows marked cycle 3), "Notes from cycle 1" and **"Notes from cycle 2"** first. Simple, never quick-and-dirty (AGENTS.md section 3, rule 4). Write the failing tests first.

### backend-dev
- **Review transitions**: `POST /api/admin/candidates/{id}/start-review`, `/request-changes` (`{ reason }`), `/approve`, `/reject` (`{ reason }`) → `200 CandidateDetail`. One slice each; use the existing entity methods (`StartReview`, `RequestChanges`, `Approve`, `Reject`); reason required, ≤ 1000 (validator → 400); invalid transition → 409; unknown id → 404. Each loads the candidate with `db.LockCandidateByIdAsync` inside a transaction, writes the audit row (capture `fromStatus` before firing; actor = `ICurrentUser` sub) in the same `SaveChanges`, commits with `CancellationToken.None`.
- **Admin upload for a candidate**: `POST /api/admin/candidates/{id}/documents` (multipart `file`, `documentTypeId`) → `201 DocumentResponse`. All seven document types; allowed from `Submitted` onward until conversion (`Draft` / `ChangesRequested` and converted candidates → 409). Same PDF rules, replace semantics, cleanup and audit (`detail: type.Code`, actor = admin sub) as the public upload: extract the shared store / replace / audit / cleanup logic from `UploadCandidateDocumentHandler` instead of copying it.
- **`Employee`** entity + configuration (schema above; `Guid.CreateVersion7`, `AuditableEntity`, `LifecycleStatus` enum with only `OnboardingInProgress`, stored as string, no Stateless machine yet). `email` encrypted through `ProtectedFields` + `FieldEncryptionInterceptor` exactly as described in "Notes from cycle 2" (AAD `hr.employees.email|<id>`); extend the model guard test to `Employee`.
- Migration `AddEmployees`: `employees` table, unique `candidate_id` FK → `candidates`, FK `candidates.converted_employee_id` → `employees`, FK `documents.employee_id` → `employees` (restrict).
- **Conversion**: `POST /api/admin/candidates/{id}/convert` → `201 EmployeeResponse` (`{ id, candidateId, fullName, email, positionTitle, lifecycleStatus, createdAt }`). Entity method on `Candidate` (allowed only when `Approved` and `ConvertedEmployeeId` is null) and on `Document` to set `EmployeeId` (keeping `candidate_id`). One transaction with the row lock: create the `Employee`, set `employee_id` on the candidate's documents, set `converted_employee_id`, write the audit row. Second attempt → 409; the unique index on `employees.candidate_id` covers the race (catch the unique violation as in `SiteRules.cs`). Works with zero documents.
- `CandidateDetail.convertedEmployeeId` is populated; regenerate and commit `openapi.json`.
- Tests:
  - Every transition endpoint: happy path, 409 from each wrong status, 400 without reason, 404, 401 / 403, audit row with the admin actor and reason.
  - Admin upload: all seven types accepted; `Draft` / `ChangesRequested` / converted → 409; replacement keeps one row; non-PDF → 400; audit row.
  - Conversion: only from `Approved`; second attempt → 409; two concurrent attempts create exactly one employee; documents get `employee_id` and keep `candidate_id`; zero documents works; raw SQL read of `employees.email` is not plain text; an employee email ciphertext moved to another row fails to decrypt.
  - Concurrency: a review transition racing a public submit / upload ends in a serial outcome.
  - **Full flow**: create → public upload → submit → start review → request changes → resubmit → start review → approve → admin upload → convert; assert final state, document ownership and the complete audit history in order.
- Gates: `dotnet build backend/CoreSuite.slnx -warnaserror`, `dotnet test backend/CoreSuite.slnx`; new-code coverage ≥ 80%.

### Main session
- `code-auditor`, then Human Gate 2. No frontend change, so no browser E2E this cycle. Add the usage rows to "Agent usage log".

## Cycle 2 scope (DONE) — kept for reference

Branch: `feat/slice-02-cycle-2`. Read "Fixed decisions", "Database schema", "State machine", "API" (rows marked cycle 2 and the public table) and "Notes from cycle 1" first.

Human directive 2026-12-03 (now AGENTS.md section 3, rule 4): **simple, never quick-and-dirty**. Known weaknesses are fixed, not filed as accepted nits. The three cycle 1 audit findings below are therefore in scope.

### backend-dev
- **Hardening from the cycle 1 audit**
  - Startup refuses the committed development key (`appsettings.Development.json`) in any environment other than Development (and other than the OpenAPI build).
  - `GET /api/admin/candidates?status=` accepts only defined enum names; numeric or undefined values → `400`.
  - **Bind every ciphertext to its context** with AES-GCM associated data: table + column + row id for fields (e.g. `hr.candidates.email|<id>`), the storage key for files. A value copied to another row, column or file must fail to decrypt. EF value converters cannot see the row id, so the field encryption mechanism from cycle 1 may need restructuring (e.g. encrypt in the entity, or in a SaveChanges + materialization interceptor); choose the simplest correct design and report it. Production has no candidate rows that must survive (there is no UI yet), so no data migration is required; say so in the report if the format change orphans existing rows.
- **File encryption**: uploaded files are stored encrypted with the same key (AES-256-GCM; the 10 MB cap makes buffering in memory acceptable). Put it behind `IFileStorageService` so callers stay unaware (decorator or inside `LocalFileStorageService`); extend the protector with a byte API rather than adding a second key.
- **Documents**: add nullable `candidate_id` (FK → `candidates`, restrict) and `employee_id` (plain column; its FK comes in cycle 3) to `documents`, plus a unique partial index on `(candidate_id, document_type_id) where candidate_id is not null` (hand-written SQL in the migration if EF cannot model it). Migration `AddDocumentOwners`.
- **Public endpoints** (anonymous; a controller base for `api/public/...` without the `Admin` policy; every query scoped by `CandidateToken.Hash(token)`):
  - `GET /api/public/candidates/{token}`: form state (name, position, the six fields for prefill, review note, expiry) + own documents (metadata only). `404` unknown token; `403` expired or status not `Draft` / `ChangesRequested`, with a machine-readable reason (`expired` / `locked`) so the portal can show the right message.
  - `POST .../documents`: multipart `file` + `documentTypeId`. PDF only (signature `%PDF-`, plus extension and content type), ≤ 10 MB (also set the request size limit), type must be one of `CandidateDocs`, `IdDocs`, `Qualifications`, `Other`. The same type again replaces: new file stored, row updated, old file deleted. If the DB save fails, delete the just-stored file. Same token guards as GET.
  - `POST .../submit`: the six fields; validator (required, lengths, date of birth in the past and not more than 120 years ago); `Candidate.Submit`; `400` validation.
  - Audit rows with actor `AuditLog.CandidateActor` for document upload / replace and for submit.
- **Admin**: `GET /api/admin/documents/{id}/content` streams the decrypted file with the stored content type and original file name; storage misses (`FileNotFoundException`, `DirectoryNotFoundException`, `UnauthorizedAccessException`) → `404`. `CandidateDetail` gains `documents: DocumentResponse[]` (`{ id, documentTypeId, documentTypeCode, originalFileName, sizeBytes, createdAt, updatedAt }`).
- Regenerate and commit `openapi.json`.
- Tests (**write the failing tests first** this time):
  - Security: unknown token → 404; expired → 403; `Submitted` / `PendingReview` / `Approved` / `Rejected` → 403 on all three public endpoints; candidate A's token never returns or changes candidate B's data or documents; download requires `Admin` (401 / 403); no public download route exists.
  - Upload: non-PDF bytes with a `.pdf` name → 400; over 10 MB → 400 / 413; disallowed type → 400; replacement keeps one row and removes the old file; DB failure leaves no orphan file; the bytes on disk are not the plain PDF; admin download is byte-identical.
  - Crypto: a field ciphertext moved to another row or column fails to decrypt; a file moved to another storage key fails; development key refused outside Development.
  - Flow: create → public GET → upload → submit → status `Submitted`, `submitted_at` set, audit rows present; resubmit after `ChangesRequested` works.
  - `?status=1` and `?status=99` → 400.
- Gates: `dotnet build backend/CoreSuite.slnx -warnaserror`, `dotnet test backend/CoreSuite.slnx`; new-code coverage ≥ 80%.

### Main session
- `code-auditor`, then Human Gate 2. No frontend change, so no browser E2E this cycle.

## Cycle 1 scope (DONE) — kept for reference

Branch: `feat/slice-02-cycle-1`.

### backend-dev
- Add `Stateless` and `MailKit` to `Directory.Packages.props` (latest stable for .NET 10) and reference them only where used.
- **Field encryption**: `IFieldProtector` (`Protect(string)` / `Unprotect(string)`) in SharedKernel with an AES-256-GCM implementation (`System.Security.Cryptography.AesGcm`; output = base64 of nonce + ciphertext + tag; random nonce per call). Key from `App:DataEncryptionKey`; fail fast in Production if missing / wrong length; a fixed development key in `appsettings.Development.json` is acceptable; not required when `AuthSetup.IsOpenApiBuild`. Apply through EF value converters in `CandidateConfiguration` (string and `DateOnly?`).
- **`Candidate`** entity (`Modules.Hr/Candidates/`) with the full state machine above (all triggers, including the ones whose endpoints come in cycle 3), `CandidateStatus` enum, token generation / hashing helper, explicit snake_case configuration.
- **`AuditLog`** entity + configuration; a small helper so handlers add the row in the same `SaveChanges`.
- **`IEmailSender`** in SharedKernel (`Task SendAsync(to, subject, body, ct)`), `SmtpEmailSender` (MailKit) configured from `Smtp:Host`, `Smtp:Port` (default 587, STARTTLS), `Smtp:User`, `Smtp:Password`, `Smtp:From`. Empty `Smtp:Host` = not configured → `emailSent: false` without attempting.
- Migration `AddCandidates` (`candidates`, `audit_logs`), scaffolded with `dotnet-ef` 10.0.15 from a temp tool path (`%TEMP%\coresuite-ef-tools` may still exist).
- The four cycle-1 endpoints, one slice each under `Modules.Hr/Features/Candidates/<Name>/` behind a thin `CandidatesController : AdminControllerBase`. FluentValidation validator for every request DTO, registered by hand in `AddHrModule`.
- Regenerate and commit `backend/src/CoreSuite.Api/openapi.json`.
- Tests:
  - Unit: every legal transition; every illegal transition throws; `Submit` guards (missing field, expired token); reason required; `RegenerateToken` status guard; token is 32 bytes base64url and only the hash is kept; `FieldProtector` round-trip, different ciphertext for equal plaintext, tampered ciphertext rejected, wrong key length rejected.
  - Integration (reuse `ApiFactory` + `OAuthFlow`; replace `IEmailSender` with a recording fake in the factory): 401 / 403 on `/api/admin/candidates`; create → 201 with a link whose token hashes to the stored `token_hash`, status `Draft`, expiry ≈ now + 7 days, audit row written; `sendEmail: true` calls the sender with the link, `false` does not; sender throwing → 201 with `emailSent: false`; list + status filter; get detail with history; unknown id → 404; validation → 400; regenerate invalidates the old hash and returns a new link; **raw SQL read of `candidates.email` is not the plain text** (ciphertext check).
- Gates: `dotnet build backend/CoreSuite.slnx -warnaserror`, `dotnet test backend/CoreSuite.slnx`; new-code coverage ≥ 80%.

### Main session
- `docker-compose.yml`: pass `App__DataEncryptionKey: ${DATA_ENCRYPTION_KEY:?set DATA_ENCRYPTION_KEY in .env}` and `Smtp__Host/Port/User/Password/From` from optional `SMTP_*` variables; document them in `.env.example`; add `DATA_ENCRYPTION_KEY` to the `.env` the CI `e2e` job writes in `.github/workflows/ci-cd.yml`.
- `code-auditor`, then Human Gate 2.
- **Before the cycle 1 merge the human must add `DATA_ENCRYPTION_KEY` (`openssl rand -base64 32`) to `/home/azureuser/coresuite/.env` on the VM and back it up**, otherwise the deploy fails on the Compose `:?` check. Losing the key makes encrypted data unrecoverable.

## Notes from cycle 1 (apply in cycles 2-5)

Status: approved by the human 2026-12-03 and merged to `main`. The VM `.env` needs `DATA_ENCRYPTION_KEY` for the deploy to succeed.

- Gate results: build 0 warnings; 167 unit, 77 integration. `code-auditor`: PASS WITH NITS, no must-fix. Coverage not measured locally (SonarCloud decides).
- Packages: `Stateless` 5.21.0 (Hr module only), `MailKit` 5.0.0 (SharedKernel only; `SendAsync` is an extension method needing `using MailKit;`).
- **Key is required in every environment** except the OpenAPI build (throwaway random key). Development reads a fixed key from `appsettings.Development.json`; `ApiFactory` generates one per run.
- `IFieldProtector` / `AesGcmFieldProtector` (SharedKernel) handle **strings only**, no associated data. File encryption in cycle 2 needs a byte/stream API.
- `HrDbContext(options, IFieldProtector)`; `OnModelCreating` now lists configurations **explicitly** (no assembly scan): add every new entity configuration there by hand. EF caches the model per process, so the first protector wins: never start a second host with a different key in one process.
- `DomainException` (SharedKernel) is thrown for illegal transitions and guard failures with user-safe messages; handlers catch it and return a failed `Result` (see `RegenerateLinkHandler`). 409 body = `ValidationProblemDetails` with key `status`. `CandidatesController.ToActionResult<T>` maps NotFound → 404, everything else → 409; cycle 2's public controller needs its own 400 / 403 mapping and cycle 3 may need a third kind.
- `Candidate.Create(fullName, email, positionTitle, now)` returns `(Candidate, token)`; `RegenerateToken(now)` returns the raw token; `CandidateToken.Hash(token)` = lower-case hex SHA-256 of the URL token string. Look candidates up by `TokenHash`.
- `Candidate.Submit(CandidateSubmission, now)` already checks status, then expiry (`now >= TokenExpiresAt`), then the six fields (trimmed, length-checked) and clears `ReviewNote`. `StartReview()`, `Approve()`, `RequestChanges(reason)`, `Reject(reason)` exist and are unit-tested. `ConvertedEmployeeId` has no entity method yet (cycle 3).
- Audit rows: `db.AddCandidateTransition(candidate, action, fromStatus, actor, now)` / `AddCandidateAction(...)` in `Auditing/AuditLog.cs`; capture `fromStatus` **before** firing the transition; constants in `CandidateAuditActions`; `AuditLog.CandidateActor = "candidate"` for public endpoints. Nothing enforces the call: every handler must make it. The test helper `ChangeAsync` skips audit rows on purpose; do not copy it into handlers.
- Email: `CandidateLinkService` builds the link from `App:PublicUrl` and sends after `SaveChanges`. A failure logs only the exception type (SMTP replies can echo the encrypted-at-rest address). SMTP timeout is 10 s per network step, so a slow server can hold the request longer: the cycle 4 UI needs a pending state on create / regenerate.
- API details: `sendEmail` missing = `false`; `CandidateDetail` is flat; history oldest first; list newest first; `?status=` binds enum names (numeric values are also accepted — audit nit, not fixed). Encrypted columns cannot be filtered or sorted in SQL.
- Test helpers in `CandidatesApiTests`: `CreateAsync`, `ChangeAsync`, `TokenOf(link)`, `Submission`, `UniqueEmail()`; `factory.EmailSender.Sent` records mail and a recipient containing `undeliverable` makes the fake throw. `CandidateTests.cs` (245 lines) and `CandidatesApiTests.cs` (242) are at the size limit: put new tests in new files.
- Audit findings moved into the cycle 2 scope (not accepted): numeric `?status=`; the committed development key is not refused outside Development; ciphertext is not bound to its row/column (no AAD). Still untested: `SmtpEmailSender` authenticate/send/disconnect (needs a real SMTP server) and the OpenAPI-build branch.
- Process deviation: backend-dev wrote the tests after the implementation, not failing-first.

## Notes from cycle 2 (apply in cycles 3-5)

Status: approved by the human 2026-12-03 and merged to `main`.

- Gate results: build 0 warnings; 237 unit, 156 integration. `code-auditor`: PASS WITH NITS, no red line broken; its two must-fix items and all nits were fixed in a second backend-dev round (the fix round itself was verified by the gates, not re-audited). Coverage not measured locally. Tests were written failing-first in both rounds.
- **Field encryption redesign**: EF value converters are gone. `FieldEncryptionInterceptor` (`Modules.Hr/Encryption/`, singleton, registered before `AuditInterceptor`) is a `SaveChangesInterceptor` + `IMaterializationInterceptor`. The seven plain `Candidate` properties are `Ignore`d; each column maps to a string shadow property `<column>_ciphertext`; `Candidate.ProtectedFields` (`ProtectedField<Candidate>`) lists them. AAD = `hr.<table>.<column>|<row id>`; column format unchanged (base64 of nonce + ciphertext + tag). `HrDbContext` no longer takes `IFieldProtector` (the "first protector wins" caveat is gone). Plain properties are refreshed only on materialization: never `Reload()` or re-query an already tracked candidate in the same context.
- **Cycle 3 `Employee.email`**: give `Employee` a `ProtectedFields` list and table constant, `Ignore` the plain property, map the shadow property as in `CandidateConfiguration`, and add the entity to `FieldEncryptionInterceptor` (`InitializedInstance` and `Seal`). Without both, the email is stored plain or not at all. Extend the model guard test `Every_candidate_column_is_either_on_the_plain_text_list_or_a_ciphertext_column` (`FieldEncryptionBindingTests`) with an Employee equivalent.
- `IFieldProtector` requires a context on every call and has `ProtectBytes` / `UnprotectBytes`. File encryption lives inside `LocalFileStorageService(rootPath, protector)`; AAD `file|<storageKey>`; on disk raw nonce + ciphertext + tag. A moved / altered / truncated file throws `CryptographicException` → download 500 (deliberately loud, not mapped to 404).
- **Migration `AddDocumentOwners` deletes all `hr.candidates` rows and their `hr.audit_logs` rows** (cycle 1 ciphertexts have no AAD and would make the admin list return 500). Irreversible; shown to the human at Gate 2.
- Hardening: `DataEncryptionSetup.CreateProtector(key, isDevelopment)` (`CoreSuite.Api/Auth`) refuses the committed development key outside Development; `EnumNameModelBinder<TEnum>` (SharedKernel) makes `?status=` accept enum names only.
- **Locking**: `Candidates/CandidateLocks.cs` has `db.LockCandidateByTokenAsync` / `LockCandidateByIdAsync` (`SELECT … FOR UPDATE`). Public upload, public submit and admin regenerate-link run in a transaction holding it and commit with `CancellationToken.None`. **Cycle 3 review transitions, admin upload and conversion must do the same** (`candidates` has no concurrency token).
- Upload: store / replace / audit / cleanup logic is in `UploadCandidateDocumentHandler` (`HandleAsync`, `SaveAsync`, `DeleteReplacedFileAsync`); extract it for the cycle 3 admin upload. Reuse `PdfUploadRules` and `DocumentResponse.From`; `[Consumes("multipart/form-data")]` + `[FromForm(Name = "...")]`. Delete-on-failure wraps only the save step; a failed delete of the replaced file is logged (document id + exception type) and the upload still succeeds. Remaining limitation: a commit that genuinely fails leaves one unreferenced encrypted file on disk (no dangling row).
- Document helpers: `DocumentTypeIds` (1–7, `AllowedForCandidates`), `db.ListCandidateDocumentsAsync`, `DocumentConfiguration.UniqueCandidateTypeIndex` (EF models the partial index), `Document.ReplaceContent(...)`. `Document.EmployeeId` is `init`-only: conversion needs an entity method. Audit: `AddCandidateAction(..., detail: type.Code)` stores the document type code in `reason`; constants `Submitted`, `DocumentUploaded`, `DocumentReplaced`.
- Public API: `PublicControllerBase` (SharedKernel, `[AllowAnonymous]`, `api/public/...`). `CandidatePortalController.ToActionResult`: `PortalErrors.NotFound` → 404; `Expired` / `Locked` → 403 `ProblemDetails` with extension `reason` = `expired` / `locked`; other failures → 409 under `status`. Guard order: unknown 404 → locked 403 → expired 403. Portal GET returns status but no id, email or token hash. Submit returns `{ status, submittedAt }`. `Candidate.IsEditableByCandidate`, `Candidate.IsTokenExpired(now)`.
- `ValidateRequestAttribute` now collects failures in its own dictionary so `[FromForm]` DTOs also return camelCase error keys.
- Download: `DocumentsController` returns `Results<FileStreamHttpResult, ProblemHttpResult>`; OpenAPI 200 = `application/pdf` binary, 404 = `ProblemDetails` (the only controller using `TypedResults`).
- Test helpers: `PortalTestKit` (`Pdf(size)`, `UploadAsync`, `PostSubmitAsync`, `ValidSubmission`, `MoveToAsync(id, status)`, `ExpireLinkAsync`, `DocumentsOfAsync`, `AuditActionsAsync`, `StoredFiles`, `CreateStaffClientAsync`, `ForbiddenReasonAsync`, `AssertFieldErrorAsync`). Handlers built by hand use `ActivatorUtilities.CreateInstance`. Pitfalls: in-memory timestamps are 100 ns, PostgreSQL keeps microseconds (compare with tolerance or reload); a test that corrupts a ciphertext must restore it in `finally`; `CandidatePortalUploadTests.cs` is at the size limit (use `DocumentUploadHardeningTests.cs`); `Candidate.ProtectedFields` is internal and there is no `InternalsVisibleTo`.
- Not exercised: HTTP 413 (TestServer does not enforce `RequestSizeLimit`; tests see 400), a lost COMMIT acknowledgement, `SmtpEmailSender` send path, the OpenAPI-build branch.
- Shell pitfall on this machine: heredocs in the Bash tool strip backslashes; write C# containing `\\` with the file tools. `dotnet` output is localized (Chinese): grep for `失败` / `通过`, not `Passed!`.

## Notes from cycle 3 (apply in cycles 4-5)

Status: approved by the human 2026-12-03 and merged to `main`. By approving, the human accepted the three items raised at Gate 2: the `createdAt` precision nit (not fixed), the UNIQUE index on `converted_employee_id`, and `Rejected` candidates accepting admin uploads.

- Gate results (Main Session re-run): build 0 warnings; 262 unit, 238 integration, 0 failures. `code-auditor`: PASS WITH NITS, no must-fix, no red line broken. Findings 1, 3 and 4 were fixed in a fix round (verified by the gates, not re-audited); finding 5 is open for the human (below). Coverage not measured locally.
- **Endpoints** (all on `CandidatesController`, `Admin` policy): `start-review`, `approve` (no body), `request-changes`, `reject` (`{ reason }`) → `200 CandidateDetail`; `documents` (multipart `file`, `documentTypeId`) → `201 DocumentResponse`; `convert` (no body) → `201 EmployeeResponse`, no `Location` header.
- **Errors for the UI**: 400 `errors.reason[0]` = "Reason is required." / "Reason must be at most 1000 characters." (checked on the untrimmed string); 400 `errors.documentTypeId[0]` = "Unknown document type."; every 409 is `errors.status[0]` with a user-safe sentence (e.g. "The candidate has already been converted to an employee."); 404 `ProblemDetails`.
- **Which action is legal when** (drive the cycle 4 buttons from `status` + `convertedEmployeeId`): start review from `Submitted`; approve / request changes / reject from `PendingReview`; regenerate link from `Draft` / `ChangesRequested`; admin upload from `Submitted`, `PendingReview`, `Approved`, `Rejected` while `convertedEmployeeId` is null; convert from `Approved` while `convertedEmployeeId` is null. Conversion does not change `status` (stays `Approved`).
- `EmployeeResponse` = `{ id, candidateId, fullName, email, positionTitle, lifecycleStatus: "OnboardingInProgress", createdAt }` (`Features/Employees/EmployeeResponse.cs`, reusable in Slice 03). `LifecycleStatus` is a one-value string enum in OpenAPI.
- **History rows** (`CandidateDetail.history`): actions `ReviewStarted`, `ChangesRequested`, `Approved`, `Rejected` carry from / to status and the trimmed reason; `DocumentUploaded` / `DocumentReplaced` carry the document type code in `reason`; `ConvertedToEmployee` has null statuses and the **employee id in `reason`**. The UI must label `reason` per action.
- Code structure: `CandidateReviewRunner` (`Features/Candidates/CandidateReview.cs`, scoped) runs lock → transition → audit → commit for status transitions only; `CandidateDocumentStore` (`Features/Documents/`, built by the handlers with `new`, not in DI) is the shared store / replace / audit / cleanup for both uploads; `Candidate` is `sealed partial` (`Candidate.Conversion.cs` holds `EnsureAcceptsAdminDocuments()` and `ConvertToEmployee()`); `Document.AssignToEmployee(id)`. Do not add public computed properties to `Candidate` or `Employee`: the model guard tests reject them.
- **Actor**: admin handlers use `currentUser.RequireUserId()` (`SharedKernel/CurrentUserExtensions.cs`), which throws when the token has no `sub`; `AuditLog.SystemActor` is removed. Use it in every new admin handler that writes an audit row.
- `Employee` (`Employees/`): `email` encrypted with AAD `hr.employees.email|<employee id>` (a new ciphertext, not a copy of the candidate's). Any new encrypted entity must be listed in both `InitializedInstance` and `Seal` of `FieldEncryptionInterceptor` and get a model guard test.
- Migration `AddEmployees` is not destructive. **Deviation**: `candidates.converted_employee_id` has a UNIQUE index (`ux_candidates_converted_employee_id`; the plan asked only for the FK) because the relation is modelled one-to-one; the auditor judged it acceptable.
- Other deviations: slice folder `Features/Candidates/ConvertToEmployee` (not `Convert`, to avoid shadowing `System.Convert`); `Rejected` candidates accept admin uploads ("from `Submitted` onward"); tests were written before the code but not run red (they could not compile).
- Accepted nit (audit finding 5): `EmployeeResponse.createdAt` on the 201 is the in-memory value (100 ns precision) and can differ from a later read below 1 µs.
- Test helpers: `ReviewTestKit` (`PostReviewAsync`, `PostAdminUploadAsync`, `PostConvertAsync`, `ConvertAsync`, `EmployeesOfAsync`, `factory.NewCandidateInAsync(admin, status)`, `factory.AuditLogsAsync(id)`, `SendWhileRowIsLockedAsync`). `CandidateRowLockTests` prove deterministically that approve, admin upload and convert wait for the candidate row lock (seen failing with the lock removed); the older race tests in `CandidateReviewConcurrencyTests` do not discriminate on their own.
- Not exercised: the conversion unique-violation catch under a real race (only a stray-row test), HTTP 413, a lost COMMIT acknowledgement, `AddEmployees` against a database with existing rows.

## Notes from cycle 4 (apply in cycle 5)

Status: approved by the human 2026-12-03 and merged to `main`.

- Gate results (Main Session re-run): frontend type-check clean, 134 Vitest (20 files), build OK; backend 0 warnings, 262 unit + 238 integration unchanged; browser E2E 5/5 on the isolated stack. `code-auditor` (Opus): FAIL on one E2E locator only (app code clean, no red line); the must-fix and all 5 nits were fixed in one fresh fix round (verified by the gates, not re-audited). Coverage of `features/hr/candidates` ≈ 99 % statements / 93 % branches (reported by the dev agent).
- **Model trial result**: Sonnet dev agents + Opus auditor held quality (1 must-fix, 1 fix round). Keep this setup for cycle 5. The weak spot was the E2E spec, which the dev agents cannot run: both locator bugs surfaced only against the real stack.
- **Reusable for cycle 5** (`frontend/src/features/hr/candidates/`): `document-types.ts` (the single seven-type constant, ids 1–7, codes + labels; filter it to the four candidate types instead of duplicating), `document-upload-form.tsx` (PDF / 10 MB client checks + type select + replace note; parameterise the allowed types and the upload function rather than copying it), `candidate-status-badge.tsx`, `CandidateApiError` / `errorMessage` pattern in `candidates-api.ts` and `use-candidate-action.ts`, `formatDateTime` in `features/hr/sites/format-date-time.ts`, `components/ui/dialog.tsx` (Radix Dialog wrapper, new this cycle).
- **Public API client**: the shared `api` in `src/api/client.ts` attaches the admin bearer token and **calls `signIn()` on any 401** (middleware). The portal must use its own `createClient<paths>({ baseUrl: '/' })` from the same generated schema **without** that middleware (still the generated client, never hand-written types), so a candidate is never redirected to the admin login.
- **Auth guard**: `routes/__root.tsx` `beforeLoad` calls `signIn()` for every path except `callbackPath`, and `RootLayout` wraps everything except the callback in `AppShell`. `/apply/$token` needs the same two exceptions (a path-prefix check is enough; keep it explicit and tested).
- Test helpers: `src/test/candidates.tsx` (`ada`, `grace`, `issuedLink`, `serve(candidates, write?)` incl. detail handler, `detailOf`, `serveDetail`, `detailId`, `openNewCandidate()`); `mockApi` in `src/test/render-app.tsx` now tolerates empty / non-JSON bodies and reads multipart bodies as a field map. jsdom cannot parse multipart through `Request.formData()`: upload tests spy on `FormData.append`.
- **E2E pitfalls (both hit this cycle)**: a Radix Sheet/Dialog's accessible name is its title, so a locator by dialog name breaks when the title changes (re-scope after the change); `getByLabel` is a substring match by default (`'Email'` also matched "Send the link by email"): use `{ exact: true }` for short labels. Run the spec against the stack before reporting if at all possible; otherwise the Main Session will.
- E2E: the database is never reset between runs, so every run creates uniquely named candidates; the public submit body is the six fields only. `e2e/` is type-checked by `tsc -b` (`tsconfig.node.json`).
- Open (optional, not in scope): the breadcrumb on `/candidates/<id>` shows only "CoreSuite" (exact-path match in `app-shell.tsx`).
- Housekeeping: a backend build on this machine rewrites `openapi.json` with CRLF only (no content change): `git checkout -- backend/src/CoreSuite.Api/openapi.json` before committing.

## Notes from cycle 5

Status: approved by the human 2026-12-03 and merged to `main`.

- Gate results (Main Session re-run): frontend type-check clean, 186 Vitest (24 files, was 134), build OK; browser E2E 7/7 on the isolated stack on the first run (new: `apply.spec.ts` unknown link + full journey). No backend change. Coverage of `features/hr/portal` 100 % statements / 98 % branches (reported by the dev agent).
- `code-auditor` (Opus): PASS WITH NITS, no red line. Must-fix: a failed background refetch after upload replaced the filled-in form with the error screen (TanStack keeps `data` on refetch error). Nits: a 403 without `expired` / `locked` reason was treated as locked; a submit 409 showed a generic text instead of `errors.status[0]`; date of birth compared with the local date (server uses UTC); E2E contexts not closed on failure; three test-quality items; `publicPrefix` needlessly exported. All 9 fixed in one round by resuming the dev agent (50 tool calls, so resuming was within the rule); verified by the gates, not re-audited.
- Structure: `features/hr/portal/` (`portal-api.ts` with its own `createClient<paths>` and no middleware, `PortalApiError` with `block` = `invalid` / `expired` / `locked`; `portal-page.tsx`, `portal-form.tsx`, `portal-schema.ts`, `portal-documents.tsx`, `portal-states.tsx`), route `routes/apply/$token.tsx`, `isPublicPath` (`/apply/` prefix) in `routes/__root.tsx`. `DocumentUploadForm` now takes `types` + `upload` props; `candidateDocumentTypes` is filtered from `documentTypes`. Test helpers in `src/test/portal.tsx`.
- Deviation: `portal-api.ts` reads the ProblemDetails extension `reason` with a narrow cast (generated `ProblemDetails` has no index signature); the auditor accepted it.
- Caddy already falls back to `index.html` (`try_files {path} /index.html`), so a direct load of `/apply/<token>` works.

## Environment facts carried over from Slice 01 (still valid)

- Admin controllers inherit `AdminControllerBase` (SharedKernel; route `api/admin/[controller]`, `Admin` policy, `ValidateRequestAttribute` runs FluentValidation). `Program.cs` sets `SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true`, so **every request DTO needs a registered validator**. `FluentValidation.AspNetCore` / DI extensions are not approved: register validators and handlers by hand in `AddHrModule`.
- Error contract: 400 and 409 are `ValidationProblemDetails` with camelCase `errors` keys; 404 is plain `ProblemDetails`. `SitesController.ToActionResult` maps any non-NotFound failure to 409 (audit nit N4: revisit when a third error kind appears — the candidate flow may need it). `openapi.json` has no `operationId`s.
- `ICurrentUser` gives the token `sub`. `AuditableEntity` + `AuditInterceptor` stamp the four audit columns; with no current user (public endpoints, seeding) the `*_by` columns stay `NULL`.
- Integration tests share `ApiFactory` (Testcontainers Postgres, temp storage dir) and `OAuthFlow`; never create another factory. EF InMemory is forbidden.
- `AuthSetup.IsOpenApiBuild` guards everything that must not run during the build-time OpenAPI export (migrations, seeding, key files, and now the encryption key check).
- Entity mappings are explicit snake_case configurations next to the entity (`Sites/SiteConfiguration.cs`, `Documents/DocumentConfiguration.cs`). Expression / partial indexes EF cannot model are hand-written SQL in the migration (see `AddSites`, `SiteRules.cs` for the unique-violation catch pattern).
- `IFileStorageService` (`UploadAsync`, `GetStreamAsync`, `DeleteAsync`), keys `yyyy/MM/{guid}`. `GetStreamAsync` throws `FileNotFoundException`, `DirectoryNotFoundException` or `UnauthorizedAccessException` for bad keys: map all three to 404. Upload then DB save is not atomic: if saving the `Document` row fails, call `DeleteAsync`.
- `DocumentType` ids are fixed 1–7 in this order: `CandidateDocs`, `IdDocs`, `EmploymentContracts`, `SignedContracts`, `HsDocs`, `Qualifications`, `Other`.
- SonarCloud conventions: pin third-party GitHub Actions to full commit SHAs; `npm ci --ignore-scripts`; never `npx <tool>` in CI; `await app.RunAsync()`; no `public partial class Program`; no function returning the same value on every path (S3516); files under 250 lines; controller actions ≤ 15 lines. New-code coverage gate is 80% for backend and frontend.
- This machine reserves TCP 5041-5140 and 5153-5252, so the API (5080) and Vite (5173) cannot bind locally; verify through the Compose stack at `https://localhost`. Local E2E recipe: `DOMAIN=localhost ADMIN_EMAIL=admin@example.com ADMIN_PASSWORD=<compliant>` (and from this slice `DATA_ENCRYPTION_KEY=<base64 32 bytes>`) in the shell for both `docker compose -p coresuite-e2e up -d --build` and `npm run e2e`, then `down -v`. Ports 80/443 must be free.
- Frontend (cycles 4-5): `@tanstack/react-table` is v9 (`useTable`); header primary action = `<HeaderAction>`; field errors map from `errors.<field>[0]` (`features/hr/sites/sites-api.ts`); test helpers `mockSignedInApi()` in `src/test/render-app.tsx`; root-route auth guard is in `routes/__root.tsx` (the public `/apply/$token` route must bypass it); shadcn CLI tries to add the unapproved `@fontsource-variable/geist` (remove it).
- Production: Azure VM, `https://coresuite-hr.eastus.cloudapp.azure.com`; secrets only in `/home/azureuser/coresuite/.env`; the deploy job copies `docker-compose.yml` to the VM and never edits those secrets. Outbound port 25 is blocked on Azure: SMTP must use 587.
- Test counts at the start of Slice 02: 49 unit, 46 integration, 56 Vitest, Playwright 4.

## Agent usage log

One row per agent run, added by the Main Session at the end of each cycle. Sub-agent figures are the ones the harness reports when the run finishes (total tokens, tool calls, wall-clock time). **The Main Session cannot read its own token count or elapsed time**: the human fills that row from `/cost` (or `/status`) before `/clear`, otherwise it stays `n/a`. Through cycle 3 the sub-agents had no `model:` and inherited the Main Session model (`claude-fable-5-2`). **From cycle 4 (human request 2026-12-03, a cost trial)**: Main Session = Opus (`.claude/settings.json` `"model": "opus"`), `backend-dev` and `frontend-dev` = Sonnet, `code-auditor` = Opus (`model:` in `.claude/agents/*.md`). These files are uncommitted on `main`: commit them with the cycle 4 code. Write the real model of each run in the table, and at Human Gate 2 of cycle 4 report whether quality held: audit must-fix count, number of fix rounds, gate re-runs, compared with cycles 2-3. If Sonnet needs more than one fix round, recommend moving the dev agents to Opus.

| Cycle | Role | Agent | Brand / model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|---|
| 2 | Main | orchestrator | Anthropic Claude Code / `claude-fable-5-2` | whole cycle | 7 min 12 s active (wall 2 h 3 min) | output 26,184 / fresh input 80,085 / cache read 2,420,509 | 19 |
| 2 | Sub | `backend-dev` | Anthropic / `claude-fable-5-2` | implementation | 29 min 15 s | 286,532 | 99 |
| 2 | Sub | `code-auditor` | Anthropic / `claude-fable-5-2` | audit | 3 min 52 s | 133,773 | 18 |
| 2 | Sub | `backend-dev` (resumed) | Anthropic / `claude-fable-5-2` | audit fix round | 10 min 12 s | 339,601 (reported for the resumed run; may include the re-read context of the first run) | 39 |
| 3 | Main | orchestrator | Anthropic Claude Code / `claude-fable-5-2` | whole cycle | 8 min 57 s active (wall 54 min) | output 25,832 / fresh input 87,782 / cache read 2,442,705 | 29 |
| 3 | Sub | `backend-dev` | Anthropic / `claude-fable-5-2` | (a) review transitions + admin upload | 9 min 47 s | 147,667 | 69 |
| 3 | Sub | `backend-dev` | Anthropic / `claude-fable-5-2` | (b) `Employee`, conversion, full flow | 9 min 45 s | 155,568 | 32 |
| 3 | Sub | `code-auditor` | Anthropic / `claude-fable-5-2` | audit (read only, no suites) | 2 min 30 s | 130,058 | 15 |
| 3 | Sub | `backend-dev` (fresh) | Anthropic / `claude-fable-5-2` | audit fix round | 4 min 34 s | 77,873 | 56 |
| 4 | Main | orchestrator | Anthropic Claude Code / `claude-opus-5-5` | whole cycle | 7 min 28 s active (wall 2 h 14 min) | output 19,653 / fresh input 166,700 / cache read 3,914,787 | 41 |
| 4 | Sub | `frontend-dev` | Anthropic / Sonnet | (a) list + create | 5 min 32 s | 88,207 | 30 |
| 4 | Sub | `frontend-dev` | Anthropic / Sonnet | (b) detail + actions + E2E spec | 9 min 57 s | 119,846 | 56 |
| 4 | Sub | `code-auditor` | Anthropic / Opus | audit (read only, no suites) | 2 min 22 s | 90,779 | 15 |
| 4 | Sub | `frontend-dev` (fresh) | Anthropic / Sonnet | audit fix round (1 must-fix + 5 nits) | 2 min 0 s | 27,208 | 12 |
| 5 | Main | orchestrator | Anthropic Claude Code / `claude-opus-5-5` | whole cycle | 7 min 2 s active (wall 54 min) | output 12,865 / fresh input 69,987 / cache read 2,468,766 | 28 |
| 5 | Sub | `frontend-dev` | Anthropic / Sonnet | portal + E2E spec | 7 min 43 s | 115,596 | 50 |
| 5 | Sub | `code-auditor` | Anthropic / Opus | audit (read only, no suites) | 2 min 50 s | 78,039 | 16 |
| 5 | Sub | `frontend-dev` (resumed) | Anthropic / Sonnet | audit fix round (1 must-fix + 8 nits) | 2 min 22 s | 123,700 (reported for the resumed run; includes the re-read context of the first run) | 5 |

Main Session rows backfilled on 2026-12-04, at the human's request, from the session transcripts with `node scripts/session-usage.mjs` (one transcript per `/clear`, matched to the cycle by its git branch). Elapsed = active time (model replies and the Main Session's own tool calls; waits for the human and for background sub-agents excluded), wall-clock in brackets. Tokens are split because every Main Session request re-reads the conversation from cache, so its cache reads are not comparable with the sub-agent totals. This is the only edit to this archived plan.

Sub-agent totals: cycle 2 = 759,906 tokens, 156 tool calls, 43 min 19 s (3 runs); cycle 3 = 511,166 tokens, 172 tool calls, 26 min 36 s (4 runs). The scopes differ (cycle 2 included the encryption redesign), so the comparison is indicative only. Cycle 4 (Sonnet dev, Opus audit) = 326,040 tokens, 113 tool calls, 19 min 51 s (4 runs); frontend-only scope, so not directly comparable to cycles 2-3. Quality: 1 audit must-fix (E2E locator broken by the sheet title change; app code clean), 1 fix round, gates re-run once by the Main Session; the first real E2E run still failed on a strict-mode locator (`getByLabel('Email')` also matched "Send the link by email"), fixed by the Main Session with `exact: true` (one line). Cycle 2: 2 must-fix, 1 fix round; cycle 3: 0 must-fix, 1 fix round. Cycle 5 (Sonnet dev, Opus audit) = 317,335 tokens, 71 tool calls, 12 min 55 s (3 runs); 1 audit must-fix (app logic), 1 fix round, gates re-run once, E2E green on the first real run (no Main Session fix needed).

Cycle 1 and Slice 01 were not recorded (figures no longer available).
