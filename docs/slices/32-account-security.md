# Slice 32: Account security

## Goal
Users look after their own password, and guessing passwords is slow, so that people outside the first business can safely have accounts (PRD §14).

## Scope
- "Forgot password" by email, and change password when signed in. Server-rendered account pages, like the sign-in page.
- Stronger password rules for new passwords.
- Rate limits on sign-in and on password reset.
- `identity.audit_logs`: history for accounts and, in later slices, members, roles and tenants. The Identity module cannot write the HR module's history.

## Out of scope
Two-factor sign-in (slice 38); single sign-on; changing the account email; forced password expiry; session lists; self-registration.

## Domain invariants
- No answer, text or status reveals whether an account exists.
- A reset link works once, for one hour, for one account, and only until the password changes.
- After a password change or reset, nothing issued before it can obtain new tokens: neither a refresh token nor a sign-in cookie.
- Passwords and tokens are never logged or written to the history.

## Acceptance Criteria

Status: **DRAFT** (2026-12-16; confirm at this slice's Gate 1a).

### Forgot password
- **AC-32.1** Given an account, when its email is entered, then a reset email is sent and the page says "If an account exists for this address, we have sent a link."
- **AC-32.2** Given no account, then the same page and status, and no email. The response time does not depend on whether an email is sent.
- **AC-32.3** Given a valid link and an acceptable new password, then the password changes, a lockout ends, and all refresh tokens of the user are revoked. An access token already issued works until it runs out (15 minutes at most).
- **AC-32.15** Given a sign-in cookie from before the password change, when it is used at `/connect/authorize` at any moment after the change, then it gives no code and leads to the sign-in page. The check happens on every authorize and token request; today the cookie is re-checked only every 30 minutes (the framework default), which would be enough to get a new 14-day refresh token.
- **AC-32.4** A link that is used, expired, altered or older than the last password change is refused with "This link is no longer valid" and a way to ask for a new one.
- **AC-32.5** Given email is switched off or fails, then the visitor sees the same page and the failure is logged without the address.

### Change password
- **AC-32.6** Given a signed-in user with the correct current password, then the password changes and their other sessions end as in AC-32.3 and AC-32.15, while the current one continues. The sidebar's user panel links to the page.
- **AC-32.7** A wrong current password changes nothing and counts towards the lockout.

### Password rules
- **AC-32.8** A new password needs at least 12 characters, may not be the account's email, may not be on a list of common passwords shipped with the application (`password1234` is refused), and needs no particular character types. The page states the rule before the first attempt and says why a password is refused.
- **AC-32.9** An existing shorter password still signs in. `ADMIN_PASSWORD` on a new installation must meet the rule or the application refuses to start, as today.

### Rate limits
- **AC-32.10** More than 20 sign-in attempts per minute from one IP address: `429` with a readable page. The lockout per account (5 wrong passwords, 5 minutes) stays.
- **AC-32.11** More than 3 reset requests per hour for one address send no further email and show the same page. More than 20 per hour from one IP address: `429`.

### History and privacy
- **AC-32.12** Password changed, password reset and account locked each write one `identity.audit_logs` row with the user id and time.
- **AC-32.13** The account pages carry `no-store`, and a reset token is not sent to other sites through the `Referer` header.
- **AC-32.14** Browser: a user changes the password, signs out and signs in with the new one.

## Open questions for Gate 1a
1. Password rule: 12 characters without forced character types? Default: yes, current guidance prefers length over forced types.

## Notes for Phase 1
- AC-32.2 needs the email to be sent outside the request. The existing outbox belongs to the HR module and to employees and candidates; choose the mechanism at Gate 1b.
