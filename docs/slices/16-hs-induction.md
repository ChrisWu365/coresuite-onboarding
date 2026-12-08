# Slice 16: H&S Induction

## Goal
The candidate completes the H&S induction in the portal, and the onboarding is ready for activation (PRD §7, spec Phase 6).

## Scope
- Portal step 3: each locked H&S version rendered in page, scroll-to-bottom required, then its quiz (100 % to pass, instant retry), then a signed H&S declaration.
- Stored quiz results and timestamps; a generated, signed H&S acknowledgement PDF; status `ReadyForActivation`.
- Completion email with the signed agreement and the H&S guide attached (the outbox gains candidate emails and several attachments).

## Out of scope
Activation (slice 17).

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-08, Human Gate 1a; all recommended defaults accepted).

Gate 1a decisions: one declaration and signature covers every locked version (one acknowledgement PDF); a failed quiz shows the score and the wrong question numbers, never the correct options; the completion email goes through the email outbox (retries, admin retry); it attaches the signed agreement, the signed H&S acknowledgement and every locked H&S document PDF; a candidate with no locked versions signs the declaration only.

"The portal" is the candidate's magic link; "locked versions" are the candidate's `hr.candidate_hs_versions` rows (fixed at the invite); "the agreement" is the signed agreement from Slice 14.

### Induction step
- **AC-16.1** Given a `ContractSigned` candidate with a working link, when they open the portal, then they see step 3 "Health & Safety induction" listing every locked version (document title and version, in title order), each rendered in the page (readable on a phone) with a download; a version's quiz (or its "I have read this document" button when it has no quiz) is enabled only after the candidate has scrolled to the bottom of that document.
- **AC-16.2** The induction response carries, per locked version, its title, version, whether it is completed, and its quiz questions with their options in stored order, never which option is correct (`correctOptionIndex` never reaches the portal; AC-15.12 extended to the candidate portal).
- **AC-16.3** Given a quiz answer (one option per question), when the candidate submits it, then the server scores it: all correct passes (the version is completed; pass time and attempt count stored); otherwise the response gives the score and the numbers of the wrong questions, but not the correct options, and the candidate may retry at once, without limit. Every attempt counts; each pass writes an audit row.
- **AC-16.4** Given a locked version without a quiz (published before Slice 15, AC-15.9), when the candidate confirms "I have read this document", then the version is completed (read-confirmed time stored, audit row).
- **AC-16.5** Validation (400, nothing changed): a quiz answer with a missing or extra answer or an option number out of range; a quiz answer for a version that has no quiz, or a read confirmation for one that has a quiz. Answering a version that is already completed returns it as completed and changes nothing.

### Declaration and signed acknowledgement
- **AC-16.6** Given every locked version is completed, the declaration ("I have read and understood the Health and Safety documents above. I will follow them and the site's food safety and hygiene rules.") is ticked and a drawn or typed signature is given (the AC-14.5 signature rules), when the candidate clicks "Sign declaration", then in one transaction: an H&S acknowledgement PDF is generated and stored as a candidate document (new document type "H&S acknowledgement"), an induction row is written (signed-at UTC and NZ time, IP address, user agent, method, typed name, the PDF's SHA-256), the candidate becomes `ReadyForActivation`, and audit rows are written.
- **AC-16.7** The H&S acknowledgement PDF shows: the candidate's legal full name and email; per locked version its title, version, the SHA-256 of its PDF and the outcome (quiz passed at <UTC / NZ time> after <n> attempts, or "read confirmed" at <time>); the declaration text; the signature image; signed-at in UTC and NZ time; IP address; user agent; signature method.
- **AC-16.8** Validation (400, nothing changed): declaration not ticked; signature invalid (AC-14.5); not every locked version completed (`induction_incomplete`).
- **AC-16.9** Given a candidate with no locked versions, then step 3 shows only the declaration and signature, and the PDF says that no H&S documents were assigned.
- **AC-16.10** Refusals for every induction endpoint (quiz, read confirmation, document download, sign): unknown token 404; rejected 403 `closed`; expired link 403 `expired` (resend works as Slice 11); any status other than `ContractSigned` 403 `no_induction`; a version that is not locked to the candidate 404. Two concurrent sign requests: one signs, the other is refused, and no second induction row or file exists (row lock). Rate limit: `public-write` (writes), `public-lookup` (reads).
- **AC-16.11** Given a PDF generation failure, when the candidate signs, then 5xx and nothing changed (still `ContractSigned`, no induction row, no stored file); signing again works.

### Completion email
- **AC-16.12** After the signing commits, a completion email is queued in the email outbox for the candidate, with a new editable email template "Onboarding complete" (predefined wording, preview, reset; Slice 08 rules), attaching the signed agreement, the signed H&S acknowledgement and every locked H&S document PDF (the "H&S guide"). It is sent with the existing retries and back-off; a failed job shows in the admin email outbox and can be retried there. The recipient address is read from the candidate when the job is sent, and the files from storage.

### After the induction
- **AC-16.13** Given a `ReadyForActivation` candidate, when they open the portal, then they see the read-only summary ("Your onboarding is complete") with "Download signed agreement" and "Download signed H&S acknowledgement"; induction writes are refused (403 `no_induction`). Only their own documents can be downloaded through the portal.
- **AC-16.14** The admin candidate detail shows `ReadyForActivation` and the induction: per locked version the outcome (quiz passed at / attempts, or read confirmed), the declaration's signed-at (UTC and NZ), IP, user agent, method and PDF hash, and an admin download of the H&S acknowledgement; the history shows the quiz passes, read confirmations and the completion; the candidate list filter includes `ReadyForActivation`.
- **AC-16.15** The interim Convert from `ReadyForActivation` keeps working as in AC-13.23 / AC-14.11 (the H&S records stay with the candidate; Slice 17 decides what moves to the employee).
- **AC-16.16** Admin endpoints: not signed in 401; unknown candidate 404.

### E2E
- **AC-16.17** E2E: an admin publishes a mandatory H&S document with a quiz and invites with review off; the candidate completes step 1, signs the agreement, scrolls the H&S document, fails the quiz once, passes it, signs the declaration, sees the completed summary and downloads the H&S acknowledgement; the admin sees `ReadyForActivation` and the induction details.
