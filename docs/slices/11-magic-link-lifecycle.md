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

Status: **CONFIRMED** (Human Gate 1a, 2026-12-07).

"Finished" means the candidate's part is done and not rejected: today `Submitted`, `PendingReview`, `Approved`; slice 13 maps this to `DetailsSubmitted` onward.

### Expired link and self-service resend
- **AC-11.1** Given a candidate who may still edit (`Draft` / `ChangesRequested`) and whose link has expired, When the link is opened, Then the portal shows a "Link expired for your security" page with a "Send me a new link" button, and none of the candidate's details.
- **AC-11.2** Given that page, When the candidate presses the button, Then a new token with a 7-day expiry replaces the old one, an email from the new `LinkResent` template (name, link, expiry) goes to the address on file, the response is `202` and says only "a new link has been sent to the email address we have on file" (no address, name or status), and a `LinkResent` audit row is written.
- **AC-11.3** Given a resend has happened, When the old link is used again (open, save or resend), Then it is refused as `404 link_not_found`; only the newest link works.
- **AC-11.4** Given a link that has not expired, When resend is called, Then `409 link_still_valid` and nothing changes or is emailed.
- **AC-11.5** Given an unknown or malformed token, When resend is called, Then `404 link_not_found` (same answer as opening it) and nothing is emailed.
- **AC-11.6** Given a `Rejected` candidate's link (expired or not), When it is opened or resend is called, Then a neutral "this application is closed" answer (`403 closed`) with no details, and nothing is emailed.
- **AC-11.7** Given email cannot be sent (not configured, or Resend fails), When resend is called, Then `503` "we could not send a new link", with "try again in a few minutes" when the mail service did not answer, "try again tomorrow" when the email limit of the day is used up, and "contact the person who invited you" for every other cause (changed after the human's bug list, 2027-01-01; wording decided by the agent), the old token is kept (so the button works again later), and no audit row is written.
- **AC-11.8** Given two resend requests with the same expired token at the same time, Then exactly one new token is issued and one email sent; the other request gets `404 link_not_found`.
- **AC-11.9** Given more than 30 resend calls per minute from one IP, Then `429` (the existing `public-lookup` policy); the response carries `Cache-Control: no-store`.
- **AC-11.10** Given a finished candidate whose link expired, When it is opened, Then today's static "Your details have already been submitted" answer (`403 locked`, no details, no resend button); When resend is called, Then `403 locked` and nothing is emailed (human, Gate 1a). The admin "regenerate link" action keeps its current rules.

### Read-only summary
- **AC-11.11** Given a finished candidate with a valid link, When the link is opened, Then `200` with the summary instead of today's `403 locked`: status in plain words ("Submitted — HR is reviewing your details" / "Approved"), the answers of every wizard step, and the uploaded documents' names and dates; no form, no edit or submit buttons.
- **AC-11.12** Given the summary, Then the IRD number shows only its last 3 digits, the bank account only its last 4 digits, health answers show Yes / No without their free-text details, and the API response itself carries only the masked values (the full values never leave the server for a finished candidate).
- **AC-11.13** Given a finished candidate, When any save, upload or submit is called, Then `403 locked` as today.
- **AC-11.14** Given a finished candidate created before slice 10 (no wizard answers), Then the summary shows what exists and "Not provided" for the rest, without an error.
- **AC-11.15** Signed-document downloads are not part of this slice; the summary has no download links until slices 14 / 16 add them.

### Email template
- **AC-11.16** Given the email templates admin page, Then the new "Link resent" template is listed, editable, previewable and resettable like the others, seeded at startup with predefined wording.

