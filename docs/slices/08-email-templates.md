# Slice 08: Email Template Management

## Goal
Let admins edit the subject and body of every email the application sends, starting from predefined templates (PRD §5).

## Scope
- `EmailTemplate` entity, one row per predefined template, seeded with today's wording so emails do not change until an admin edits them.
- Admin endpoints and UI: list, edit (subject, body), preview with sample data, send a test email to the signed-in admin, reset to the predefined wording.
- The three senders (`CandidateLinkService`, `SendContract`, `EmailOutboxProcessor`) render their email from the stored template instead of hard-coded text.

## Out of scope
- Admin-created templates (no code would send them), HTML email, template version history (the audit log records who changed what and when), attachments in templates, per-site or per-language templates.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-06). Tests reference these IDs (`docs/rules/03-verification.md` §6).

Decisions (human, Human Gate 1a): *Default* is a shared layout around every email holding the greeting and signature lines; templates are plain text; only the predefined templates exist (no admin-created ones); a "send me a test email" action is included (industry standard); the audit log is the only history. "Employee notification" is one template per notification email (contract, H&S), as recommended. At Human Gate 1b (2026-12-06) the human chose to seed *Default* with the greeting `Hello {{Name}},` around `{{Content}}`; the per-email templates drop their own greeting, so the contract email gains a "Hello" line (the only intended wording change under AC-08.1).

- **AC-08.1** Given a fresh or migrated database, Then four templates exist: *Employee onboarding invitation* (candidate submission link), *Contract notification* (contract emailed to the employee), *H&S notification* (H&S acknowledgement link), and *Default* (layout that wraps every email: greeting/signature lines around `{{Content}}`), each with today's wording, so the sent emails are unchanged until edited.
- **AC-08.2** Given a signed-in admin, When they open the templates list, Then they see each template's name, subject, and last edit (time and admin, or "predefined").
- **AC-08.3** Given a valid subject (1-200 chars) and body (1-10,000 chars), When the admin saves a template, Then the next email of that kind uses it, and `AuditLog` records `EmailTemplateUpdated`.
- **AC-08.4** Given a subject or body with an unknown placeholder, or a body missing a required placeholder (`{{Link}}` in the invitation and H&S templates, `{{Content}}` in Default), When saving, Then `400` with the field and the placeholder named, and nothing is saved.
- **AC-08.5** Placeholder values (names, titles, links) are inserted as plain text exactly once: a value that itself contains `{{...}}` is not expanded.
- **AC-08.6** Given a template with unsaved edits, When the admin previews it, Then the rendered subject and body (inside the Default layout) are shown with sample data, and nothing is sent or saved.
- **AC-08.7** Given an edited template, When the admin resets it, Then the predefined wording is restored and `AuditLog` records `EmailTemplateReset`.
- **AC-08.8** Given two admins editing the same template, When the second saves from a stale copy, Then `409` and the first admin's text is kept.
- **AC-08.9** Given an unknown template, Then `404`; given no sign-in, `401`; given a non-admin, `403`.
- **AC-08.10** The contract PDF attachment, the outbox retry behaviour, and the "email failed" handling of every sender are unchanged.
- **AC-08.11** Given a template with saved or unsaved edits, When the admin chooses "Send me a test email", Then the rendered email (inside the Default layout, sample data, subject prefixed `[Test] `) is sent synchronously to the signed-in admin's own email address only, nothing is saved, and the UI confirms it; if email is not configured or the send fails, `502` with a "test email could not be sent" message.
