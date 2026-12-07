# Slice 13: Onboarding State Machine and Contract Generation

## Goal
The candidate record becomes the onboarding record with the spec's status list, and the employment agreement is generated from the locked template, either right after the candidate's details or after HR review (PRD §7 decisions 2-5, spec Phase 1, 4 and Phase 5 step 1).

## Scope
- New `CandidateStatus` list and Stateless machine; a data migration mapping today's statuses; the review handlers, portal access and dashboard follow.
- The invite locks the latest contract template version and the current version of every active mandatory H&S document; a `require_review_before_contract` toggle (default off).
- Contracts can belong to a candidate; contract generation merges the candidate's details into the locked `.docx` and converts it to PDF; the onboarding status follows contract events.
- Review branch: `PendingReview`, HR can adjust the pay rate and "Approve & Generate Contract"; the candidate is emailed to resume. Request changes reopens step 1.
- Portal step 2 (view only): the agreement and "Download unsigned draft".

## Out of scope
Signing (slice 14); H&S induction (slice 16); activation (slice 17). May be split into two slices at Human Gate 1.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-07, Human Gate 1a; all recommended defaults accepted).

Gate 1a decisions: request changes returns to `Invited` (amends PRD §7 decision 2, where it read `DetailsSubmitted`); no `Expired` candidate status in this slice (link expiry stays token-based with self-service resend); no recruiter email on `PendingReview` (dashboard queue); the "agreement ready" email is sent after the commit and its failure does not undo the approval; migrated `PendingReview` candidates lock the most recently changed active template at approval; the slice is delivered whole (not split).

"Admin" below is a signed-in administrator; "the portal" is the candidate's magic link (`/apply/{token}`).

### Invite and version locking
- **AC-13.1** Given at least one active contract template, when the admin invites a candidate with preferred name, email, job role, pay rate, start date, optional mobile phone, "review before contract" (default off) and a contract template (default: the most recently changed active one), then the candidate is created in `Invited`, locked to that template's current version and to the current version of every active mandatory H&S document, an audit row is written, and the response shows the locked template title and version.
- **AC-13.2** Given an invited candidate, when a new version of its contract template or of a locked H&S document is published (or the template / document is deactivated), then the candidate's locked versions do not change.
- **AC-13.3** Given no active contract template, or a chosen template that is inactive or unknown, when the admin invites, then the invite is refused (409 / 400 on `contractTemplateId`) and nothing is created.
- **AC-13.4** Given a missing start date or a start date before today (NZ), when the admin invites, then 400 on `startDate`; the other invite rules (pay rate, email, duplicates) are unchanged.

### Status machine and data migration
- **AC-13.5** The candidate status is one of `Draft`, `Invited`, `DetailsSubmitted`, `PendingReview`, `ContractReady`, `ContractSigned`, `ReadyForActivation`, `Active`, `Rejected`, changed only through the state machine: submit (`Invited` -> `DetailsSubmitted` -> `PendingReview` or `ContractReady`), approve & generate (`PendingReview` -> `ContractReady`), request changes (`PendingReview` -> `Invited`), reject (`PendingReview` -> `Rejected`). Any other trigger is refused with 409 and changes nothing; every transition writes an audit row. (`ContractSigned` onward are entered by slices 14, 16, 17.)
- **AC-13.6** Given existing candidates, when the migration runs, then `Draft` and `ChangesRequested` become `Invited`, `Submitted` and `PendingReview` become `PendingReview` (review on), `Approved` and converted becomes `Active`, `Approved` and not converted becomes `ReadyForActivation`, `Rejected` stays; no candidate data, document or audit row is lost.
- **AC-13.7** Given a migrated `ReadyForActivation` candidate, when the admin converts it, then the employee is created as today (idempotent); conversion is refused (409) in every other status. (Slice 17 replaces this with "Activate Worker".)

### Contract generation, automatic branch
- **AC-13.8** Given review off and complete details, when the candidate submits, then in one transaction the locked `.docx` is merged with the candidate's details (`legal_full_name` = first, middle and last legal name; `preferred_name`; `residential_address`; `job_role`; `hourly_rate` as `$23.50`; `start_date`; `ird_number`; `agreement_date` = NZ date of generation), converted to PDF and stored as the candidate's unsigned agreement; a contract linked to the candidate is created in `Sent` (no sign-by date); the candidate is `ContractReady`; audit rows are written for the submission, the contract and each status change; the portal moves to step 2.
- **AC-13.9** Given the PDF converter fails, when the candidate submits, then 502 and nothing changed: status still `Invited`, no contract, no stored file; submitting again works.
- **AC-13.10** Given incomplete details, when the candidate submits, then 400 naming the first missing field (unchanged behaviour).

### Review branch
- **AC-13.11** Given review on, when the candidate submits complete details, then the candidate is `PendingReview`, no contract exists, and the portal shows the read-only summary ("HR is reviewing your details").
- **AC-13.12** Given a `PendingReview` candidate, when the admin clicks "Approve & Generate Contract", optionally with a new pay rate (same rules as the invite), then the agreement is generated with that rate as in AC-13.8, the candidate is `ContractReady`, a changed pay rate is recorded in the audit row, and the candidate is emailed a new link to continue at step 2 (the old link stops working). An email failure does not undo the approval: the response says the email was not sent and gives the link to copy.
- **AC-13.13** Given the converter fails, when the admin approves, then 502 and nothing changed (still `PendingReview`, no contract, no file, no email).
- **AC-13.14** Given a `PendingReview` candidate, when the admin requests changes with a reason, then the candidate is `Invited`, the link expiry restarts, step 1 is editable again and shows the reason; submitting again goes back to `PendingReview`. Reject works as today (`Rejected`, portal 403 `closed`).
- **AC-13.15** Approve, request changes or reject in any other status -> 409; unknown candidate -> 404; not signed in -> 401. Two decisions at the same time on one candidate: the second waits for the first and gets 409 (row lock); two concurrent submits create one contract only.

### Portal
- **AC-13.16** Given an `Invited` candidate, the portal is the editable wizard; `PendingReview`, `ReadyForActivation` and `Active` get the read-only summary and edits are refused with 403 `locked`; `Rejected` gets 403 `closed`.
- **AC-13.17** Given a `ContractReady` candidate, when they open the portal, then step 2 shows the agreement (title, job role, pay rate, start date) and "Download unsigned draft", which downloads that agreement's PDF. No other candidate document can be downloaded through the portal; an unknown token gets 404 and a candidate without a generated agreement 403.
- **AC-13.18** Given a `ContractReady` candidate whose link has expired, when they open the portal, then they see the expired page and the self-service resend works as in Slice 11.

### Admin UI and dashboard
- **AC-13.19** The candidate list, filter, detail and history show the new statuses; the detail shows the start date, the review setting, the locked template version and H&S versions, and the generated agreement with an admin download.
- **AC-13.20** The dashboard review queue counts `PendingReview` candidates only.
- **AC-13.21** The "agreement ready" email (link to continue) is a new editable email template with predefined wording, preview and reset (Slice 08 rules).
- **AC-13.22** E2E: an admin invites with review off, the candidate completes step 1 and downloads the unsigned draft at step 2.

### Interim conversion (added at implementation, human 2026-12-07)
- **AC-13.23** Given a `ContractReady` candidate (or a migrated `ReadyForActivation` one), when the admin converts it to an employee, then the employee is created as today (idempotent, 409 on a second conversion), the candidate becomes `Active` (audited), and a generated agreement moves to the new employee as a `Sent` contract (its `employee_id` set, `candidate_id` kept), so HR records the signed copy with the existing "upload signed contract" action. Conversion in any other status is refused with 409. Slice 17 replaces this with "Activate Worker".
