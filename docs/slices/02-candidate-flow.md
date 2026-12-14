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

## Acceptance Criteria

Status: **CONFIRMED** (as implemented; reverse-engineered from the code and tests and confirmed by the human on 2026-12-04). Medium gaps are scheduled into the robustness cycle; Low gaps are deferred, neither scheduled nor accepted. Evidence in brackets: integration tests in `CoreSuite.IntegrationTests`, unit tests (UT) in `CoreSuite.UnitTests`, E2E specs in `frontend/e2e/`. Paths: admin `/api/admin/candidates` (Admin policy), public `/api/public/candidates/{token}`.

### Link creation
- **AC-02.1** Given an admin, When POST `/candidates` with fullName, email (valid, ≤ 320), positionTitle (≤ 200) and sendEmail, Then `201` with a `Draft` candidate, a one-time `/apply/{token}` URL (32 random bytes base64url, only its SHA-256 stored) and expiry = now + 7 days. [`CandidatesApiTests.Create_returns_201_with_a_draft_candidate_and_a_one_time_link`, `CandidateTests` UT]
- **AC-02.2** Given a blank, over-long or malformed field, When creating, Then `400` naming the field; nothing is stored or emailed. [`CandidatesGuardTests.Invalid_create_request_returns_400_naming_the_field`]
- **AC-02.3** Given sendEmail = true, When created, Then the link is emailed after the save; if the sender fails the request still succeeds with `emailSent = false`. [`CandidatesEmailAndEncryptionTests`]
- **AC-02.4** Given a candidate, Then email, date of birth, phone, address and emergency-contact fields are stored as ciphertext bound to the row; two candidates may share an email. [`CandidatesEmailAndEncryptionTests.Personal_information_is_stored_as_ciphertext`]
- **AC-02.5** Given a `Draft` or `ChangesRequested` candidate, When POST `/{id}/link`, Then a new token with a fresh 7-day expiry is issued and the old token gives `404`, also when the old link had expired. [`CandidatesGuardTests.Regenerate_is_allowed_again_after_changes_are_requested`, `CandidatesApiTests.Regenerate_invalidates_the_old_hash…`]
- **AC-02.6** Given any other status, When regenerating, Then `409` under `status`; an unknown id gives `404`. [`CandidatesGuardTests.Regenerate_returns_409_when_the_candidate_can_no_longer_edit`]
- **AC-02.7** Given no token or a non-Admin token, When calling any admin candidate endpoint, Then `401` / `403` and nothing changes. [`CandidatesAuthorizationTests`, `CandidateReviewAuthorizationTests`]
- **AC-02.8** Given the list, Then candidates come newest first with an optional case-insensitive `?status=` filter; a number or unknown value gives `400`. [`CandidatesApiTests.List_is_newest_first…`, `CandidatesStatusFilterTests`]

### Public portal
- **AC-02.9** Given a valid token on an editable candidate (`Draft` / `ChangesRequested`), When GET, Then `200` with name, position, status, expiry, saved fields, reviewNote and document metadata. [`CandidatePortalFlowTests.After_changes_are_requested_the_form_is_prefilled…`]
- **AC-02.10** Given an unknown, blank or replaced token, When calling any public endpoint, Then `404` "This link is not valid." [`CandidatePortalSecurityTests.Unknown_token_returns_404_on_every_public_endpoint`]
- **AC-02.11** Given an expired editable link, When GET, upload or submit, Then `403` with `reason=expired` and nothing changes. [`CandidatePortalSecurityTests.Expired_token_returns_403_with_reason_expired…`]
- **AC-02.12** Given `Submitted`, `PendingReview`, `Approved` or `Rejected`, When calling any public endpoint, Then `403` with `reason=locked` (checked before expiry). [`CandidatePortalSecurityTests.A_candidate_that_can_no_longer_edit_gets_403_with_reason_locked…`]
- **AC-02.13** Given a token, Then only that candidate's data and documents are reachable (lookup by token hash, never by id); there is no public download route. [`CandidatePortalSecurityTests.One_candidates_token_never_returns…`, `There_is_no_public_download_route`]
- **AC-02.14** Given a PDF and a type in {CandidateDocs, IdDocs, Qualifications, Other}, When POST `/documents`, Then `201` and the file is stored encrypted; a second upload of the same type replaces the document and deletes the old file. [`CandidatePortalUploadTests`]
- **AC-02.15** Given a missing, empty, > 10 MB (exactly 10 MB is accepted), non-PDF (name, content type, `%PDF-` bytes), control-character name or disallowed type, When uploading, Then `400`. [`CandidatePortalUploadTests`, `CandidateDocumentGuardTests` UT]
- **AC-02.16** Given a database save failure on upload, Then no file is left in storage. [`CandidatePortalUploadTests.A_failed_database_save_leaves_no_file_behind`]
- **AC-02.17** Given an editable, unexpired link, When POST `/submit` with date of birth (past, ≤ 120 years), phone, address and emergency contact name / phone / relationship (required; max 50 / 500 / 200 / 50 / 100), Then `200` with `Submitted` and submittedAt, and the previous reviewNote is cleared; documents are optional. [`CandidatePortalFlowTests.Create_open_upload_and_submit…`, `CandidatePortalRulesTests`]
- **AC-02.18** Given a missing, blank, over-long or malformed field, When submitting, Then `400` naming the field and the status is unchanged. [`CandidatePortalFlowTests.An_incomplete_or_invalid_submission_returns_400…`]
- **AC-02.19** Given a double click or simultaneous submit / upload, Then exactly one takes effect (row lock). [`CandidatePortalConcurrencyTests`]
- **AC-02.20** Given an invalid, expired or locked link in the browser, Then the portal shows the matching state page; a `403` during upload or submit swaps the form for it. [`portal-page.test.tsx`; E2E only for the unknown link, `apply.spec.ts`]

### Review transitions (row lock and audit row in the same transaction)
- **AC-02.21** Given `Submitted`, When start-review, Then `PendingReview`. [`CandidateReviewTransitionTests.A_legal_transition_returns_200…`]
- **AC-02.22** Given `PendingReview`, When approve / reject / request-changes, Then `Approved` / `Rejected` / `ChangesRequested`; reject and request-changes need a reason (non-blank, ≤ 1000, trimmed), else `400`. [`CandidateReviewTransitionTests`, `CandidateTransitionTests` UT]
- **AC-02.23** Given any other from-status, Then `409` "'X' is not allowed while the candidate is Y." under `status`; unknown id `404`; `Approved` and `Rejected` are final. [`CandidateTransitionTests.Final_statuses_refuse_every_trigger` UT]
- **AC-02.24** Given `ChangesRequested`, Then the same link works again until its original expiry, shows the reviewNote, and resubmits to `Submitted`; the loop can repeat. [`CandidateReviewTransitionTests.Requesting_changes_reopens_the_link…`]
- **AC-02.25** Given two reviewers at once, or a review racing a candidate submit / upload, Then exactly one wins and the other gets `409`. [`CandidateReviewConcurrencyTests`, `CandidateRowLockTests`]
- **AC-02.26** Given `Submitted` / `PendingReview` / `ChangesRequested` / `Approved` / `Rejected`, When an admin uploads a document (any of the 7 types), Then `201`, audited with the admin as actor; `Draft` or converted gives `409`, bad file / type `400`, unknown candidate `404`. [`CandidateAdminUploadTests`]

### Conversion
- **AC-02.27** Given an `Approved` candidate, When POST `/{id}/convert`, Then `201` and in one transaction an `OnboardingInProgress` employee is created with the six profile fields copied, documents are re-pointed to it, `ConvertedEmployeeId` is set, and the candidate stays `Approved`. [`CandidateConversionTests.Converting_an_approved_candidate_creates_the_employee_and_hands_over_its_documents`]
- **AC-02.28** Given no documents, When converting, Then it succeeds. [`CandidateConversionTests.A_candidate_without_documents_can_be_converted`]
- **AC-02.29** Given a status other than `Approved`, When converting, Then `409` and nothing changes; unknown id `404`. [`CandidateConversionTests.Converting_a_candidate_that_is_not_approved_returns_409…`]
- **AC-02.30** Given an already converted candidate or two simultaneous conversions, Then `409` "already been converted" and exactly one employee exists (unique index `ux_candidates_converted_employee_id`). [`CandidateConversionGuardTests.Two_conversions_at_the_same_moment…`]
- **AC-02.31** Given an unauthenticated or non-admin caller, When converting, Then `401` / `403`. [`CandidateConversionGuardTests`]
- **AC-02.32** Given the full journey create → upload → submit → review → request changes → resubmit → approve → convert, Then it ends in an employee. [`CandidateFullFlowTests`, `apply.spec.ts`, `candidates.spec.ts`]

### Audit and detail
- **AC-02.33** Given any create, regenerate, submit, review decision, document upload / replace or conversion, Then an audit row (action, from / to status, reason, actor: admin id or the fixed candidate actor) is written in the same save. [`CandidatesApiTests.Create_writes_one_audit_row…`, `CandidateAdminUploadTests`]
- **AC-02.34** Given the detail GET, Then decrypted fields, history (oldest first) and document metadata are returned. [`CandidatesApiTests.Get_returns_the_detail_with_decrypted_fields_and_history`]

### Robustness cycle (CONFIRMED by the human 2026-12-04; closes GAP-02.1, 02.2, 02.5)
- **AC-02.35** Given a candidate under review, When the admin requests changes, Then the link expiry is reset to 7 days from that moment.
- **AC-02.36** Given an employee or any candidate that is not `Rejected` with the same email (case-insensitive, trimmed), When the admin creates a candidate with that email, Then `409` under `errors.email` and nothing is created; two simultaneous creates with one email give one `201` and one `409`. *(Superseded in part by AC-26.2 and AC-26.7, slice 26: only an employed employee or an open, not yet activated candidate blocks the email.)*
- **AC-02.37** Given an approved candidate whose email already belongs to an employee, When converted, Then `409` under `errors.status` and no employee is created.
- **AC-02.38** Given one client IP, When it exceeds 30 public link lookups or 10 public uploads per minute, Then `429` with `Retry-After`; the portal shows "Too many attempts. Please wait a minute and try again."
- **AC-02.39** Given a candidate id that does not exist, When the admin opens its detail page, Then "Candidate not found." with a link back to the list and no Retry button.

### Gaps
- **GAP-02.1** (Medium) **Scheduled: robustness cycle.** No rate limiting on public token lookups or uploads (`SharedKernel/PublicControllerBase.cs`); 256-bit tokens make guessing infeasible, but invalid-token probes and 10 MB uploads per valid link are unthrottled.
- **GAP-02.2** (Medium) **Scheduled: robustness cycle.** Requesting changes does not extend the link expiry (`Candidate.cs:156`); if 7 days pass during review the candidate sees "expired" and the admin must regenerate. Untested, and the admin UI gives no warning.
- **GAP-02.5** (Medium) **Scheduled: robustness cycle.** No duplicate protection: the same email can have several candidates (asserted by a test), and converting both creates two employees with one email.
- **GAP-02.3** (Low) The expired page does not tell a `ChangesRequested` candidate that their earlier submission is kept.
- **GAP-02.4** (Low) A rejected candidate gets "locked" and never sees the reason; `Rejected` is terminal with no reopen. Spec is silent.
- **GAP-02.6** (Low) No admin cancel / withdraw for a candidate or link; abandoned `Draft` candidates stay in the list forever.
- **GAP-02.7** (Low) One document per type (max 4) with no delete for the candidate, only replace; no total-size cap or malware scan.
- **GAP-02.8** (Low) Admin uploads are allowed on `Rejected` candidates.
- **GAP-02.9** (Low) Approval needs no documents (deliberate); an approved candidate can have no ID document.
- **GAP-02.10** (Low) Link email is best effort with no resend other than regenerating (which invalidates the old link).
- **GAP-02.11** (Low) After submitting, the candidate cannot see what they submitted; reloading the confirmation page shows "locked".
- **GAP-02.12** (Low) E2E covers only the unknown-link state and the happy path; expired / locked / changes-requested / regenerate are covered only by component tests.
- **GAP-02.13** (Low) Submit validation exists in both the validator and the entity with no drift test; no phone format check beyond length.
