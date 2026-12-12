# Slice 20: Starter content: email sign-off and sample templates

## Goal
Every email ends with a sign-off and says why the recipient got it, and an admin setting up contract and H&S templates can download a sample that shows what a valid upload looks like, without the system ever putting unreviewed legal or H&S wording into use (PRD §10).

## Scope
- The seeded *Default* email layout (`EmailTemplateCatalog`) gains a sign-off and a footer; "reset to default" restores the new wording.
- A sample contract template (`.docx`) using the merge tags, and a sample H&S document (`.docx`), each marked as a sample; offered for download from the contract templates and H&S documents pages (empty state and upload dialog).
- A guard so an unedited sample cannot be published as a real template.

## Out of scope
Drafted legal clauses or site-specific H&S content; seeding or activating any contract or H&S template; HTML email; a company-name setting; changing the per-email templates' wording.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-12, Gate 1a; recommended defaults accepted: generic sign-off, no reply promise, sample guard on publish, no data migration, skeleton samples only). Amends AC-08.1 (the seeded *Default* wording).

- **AC-20.1** Given a database without a *Default* email template row, when the API starts, then the seeded *Default* is the greeting, `{{Content}}`, a sign-off and a footer, in this order, still plain text with `{{Content}}` required. Wording (Gate 1a): sign-off `Kind regards,` / `The HR team`; footer `You received this email because your onboarding has been started. If you did not expect it, please ignore it and do not use the link.` (the `EMAIL_FROM` inbox is not monitored, so the footer promises no reply).
- **AC-20.2** Given an existing *Default* row, edited or not, when the new version starts, then the row is unchanged (seeding only inserts missing keys).
- **AC-20.3** Given the *Default* template, when an admin resets it to default, then it holds the new wording of AC-20.1 and an audit row is written as today.
- **AC-20.4** Given the seeded *Default*, when any email is sent (the seven predefined kinds, a queued outbox email and the admin test email) or previewed, then its body ends with the sign-off and footer, and every per-email template's own wording is unchanged.
- **AC-20.5** Given an admin on the contract templates page, when there are no templates (empty state) or the upload dialog is open, then a "Download sample template" action downloads a `.docx` that uses every whitelisted merge tag (including the mandatory `{{legal_full_name}}`, `{{hourly_rate}}`, `{{job_role}}`), has section headings with placeholder text instead of drafted clauses, and states on its first page that it is a sample, not legal advice, and must be reviewed before use.
- **AC-20.6** Given the sample contract, when an admin previews it, then the preview works like any valid template (merged sample data, PDF).
- **AC-20.7** Given a `.docx` that still contains the sample marker text, when an admin creates a contract template or publishes a new version with it, then the response is 400 on `file` asking them to replace the sample wording, and nothing is stored.
- **AC-20.8** Given an admin on the H&S documents page, when there are none or the upload dialog is open, then a "Download sample document" action downloads a `.docx` with induction section headings and placeholders for the site's own hazards and controls, marked as a sample that is not H&S advice; uploading it while the marker text is present is refused like AC-20.7 (400 on `file`, nothing stored).
- **AC-20.9** Given a fresh install, then no contract or H&S template exists: the samples are never seeded or activated.
- **AC-20.10** Given an anonymous caller or a signed-in non-admin, when they request a sample download, then the response is 401 / 403 like the other template endpoints.

### Gaps

- **GAP-20.1** The sample guard reads `.docx` uploads only. An admin who saves the H&S sample as PDF and uploads that is not stopped: reading PDF text needs a package that is not approved, and the guard only prevents an accidental upload, it is not a security control. Accepted by the human at Gate 1b (2026-12-12).
