# Slice 11: Magic Link Lifecycle

## Goal
A candidate whose link expired gets a new one without HR, and a candidate who has finished sees a read-only summary instead of an error (PRD §7, spec Phase 2).

## Scope
- Expired-link page with a "Send me a new link" button: a fresh token and 7-day expiry, emailed to the address on file; rate-limited, and the response never reveals more than the link already did.
- Read-only summary once the candidate's part is finished: their answers (sensitive values masked) and, once later slices produce them, downloads of their own signed documents.
- A new email template for the resent link.

## Out of scope
SMS; changing the email address from the portal; signed-document downloads before slice 14 / 16 produce them.

## Acceptance Criteria

Status: **DRAFT** (drafted when the slice starts, confirmed at Human Gate 1a).
