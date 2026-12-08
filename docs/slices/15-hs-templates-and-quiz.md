# Slice 15: H&S Templates and Quiz

## Goal
Admins upload H&S documents as PDF or Word and attach a 3-5 question multiple-choice quiz to each version (PRD §7, spec §2.C).

## Scope
- `.docx` H&S uploads converted to PDF on upload (the converter from slice 12).
- `quiz_questions` (jsonb) per H&S version: 3-5 questions, each with options and one correct answer; immutable once the version is published.

## Out of scope
Taking the quiz (slice 16); quizzes for existing employees' acknowledgement links.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-08). Tests reference these IDs (`docs/rules/03-verification.md` §6).

Decisions (human, Gate 1a, 2026-12-08): a quiz is required only on mandatory documents; quizzes are strictly immutable (a fix is a new version, employees re-acknowledge); versions without a quiz stay usable for onboarding (Slice 16 treats them as read + declaration, invites are never blocked); a Word upload stores only the converted PDF.

All endpoints are admin-only unless stated. "Valid quiz" means AC-15.6.

### Word uploads
- **AC-15.1** Given a valid `.docx` (the AC-12.8 file rules: ≤ 10 MB, plain Word, no macros, no external links other than hyperlinks, zip-bomb guard), When the admin creates an H&S document or publishes a new version with it, Then the file is converted to PDF through `IPdfConverter` before anything is stored, the PDF (named `<original name>.pdf`) becomes the version's document exactly as an uploaded PDF would (AC-05.1 / AC-05.2), and employees and candidates only ever receive the PDF.
- **AC-15.2** Given a PDF upload, Then create and publish behave as before (AC-05.1 to AC-05.4), apart from the quiz rules below.
- **AC-15.3** Given a file that is neither a valid PDF nor a valid `.docx`, When uploading, Then `400` on `file`, and nothing is stored.
- **AC-15.4** Given the converter is down, times out, or returns something that is not a PDF, When a `.docx` is uploaded, Then `502` with a friendly message; no document, version, file or audit row is written and the current version is unchanged.

### Quiz
- **AC-15.5** Given a create or publish request with a valid quiz, Then the quiz is stored on that version (`quiz_questions` jsonb) and the response returns it.
- **AC-15.6** A valid quiz has 3-5 questions; each question has text (trimmed, 1-500 characters) and 2-5 options (trimmed, 1-200 characters, distinct ignoring case within the question), exactly one of them correct. Anything else is `400` on `quiz` naming the problem and the question number, and nothing is stored.
- **AC-15.7** Given a mandatory H&S document, When creating it or publishing a version without a quiz, Then `400` `quiz_required`. A non-mandatory document's version may have no quiz.
- **AC-15.8** Given a published version, Then no endpoint changes its quiz or file; a corrected quiz is published as a new version (which re-targets employees as in AC-05.9).
- **AC-15.9** Given versions published before this slice, Then they have no quiz and stay valid; the admin sees "No quiz" for them, and invites keep locking them (Slice 16 skips the quiz for such a version).
- **AC-15.10** Given the H&S document detail, Then each version shows its source format (PDF / Word) and its quiz read-only (questions in order, options, the correct one marked), or "No quiz".
- **AC-15.11** Given the upload and new-version dialogs, Then they accept `.pdf` or `.docx`, include a quiz editor (add / remove questions within 3-5 and options within 2-5, pick the correct option) that checks the AC-15.6 rules before sending, and the new-version dialog starts from a copy of the current version's quiz.
- **AC-15.12** Given the employee H&S link (Slice 05 portal), Then no response contains quiz questions or answers.
- **AC-15.13** Given an anonymous caller, `401`; a signed-in non-admin, `403`; an unknown document id, `404` (existing AC-05.16 behaviour, checked for the changed endpoints).
