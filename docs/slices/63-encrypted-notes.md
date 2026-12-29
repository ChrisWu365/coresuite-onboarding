# Slice 63: Encrypting the notes HR types

## Goal
What HR writes about a person is stored encrypted, as the person's other details are. Split from slice 51 on 2026-12-30, which answered the open question of slices 46 and 49.

## Why
`candidates.review_note` and `audit_logs.reason` are plain text in the database. HR types both when it asks a candidate for changes or closes one, and the text can name health, family or a visa. The neighbours `unmet_condition` and `offboarding_notes` are encrypted. Backups are encrypted, the database volume is not.

## Scope
- `candidates.review_note` becomes a `ProtectedField`.
- `audit_logs.reason`: only the free text people type is encrypted; fixed texts (site names, step names, ids) stay readable, because lists filter on them. Design question: a second, encrypted column for typed text.
- Existing rows are encrypted at start-up, as the email fingerprints were filled (`EmailFingerprintBackfill`); the plain values are removed. This rewrites data and cannot be undone by going back to an older version.

## Out of scope
Site names and other data about no person.

## Acceptance Criteria

Status: **DRAFT** (not written yet; they are drafted when the slice starts).
