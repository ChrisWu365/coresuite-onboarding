# Slice 32: Account security and two-factor sign-in

Holds the former slice 38 (merged by the human, 2026-12-18). Its ACs keep their IDs (`AC-38.n`).

## Goal
Users look after their own password, guessing passwords is slow, and a stolen password alone does not open a company's bank, IRD and health data (PRD §14). Delivered before anyone outside the first business is invited.

## Scope

### Passwords and sessions
- "Forgot password" by email, and change password when signed in. Server-rendered account pages, like the sign-in page.
- Stronger password rules for new passwords.
- Rate limits on sign-in and on password reset.
- `identity.audit_logs`: history for accounts and, in later slices, members, roles and tenants. The Identity module cannot write the HR module's history.

### Two-factor sign-in
- A second step at sign-in with a code from an authenticator app (TOTP), using ASP.NET Core Identity's own support.
- Required for every member, whatever their role (human, 2026-12-18, Gate 1a: it is what makes an 8-character minimum acceptable). Employees and candidates use portal links and are not affected. Slice 34 requires it for platform administrators as well.
- Recovery codes, and setting up the second step, moving it to a new phone and making new recovery codes on the account pages. Nobody can switch it off.

## Out of scope
Single sign-on; changing the account email; forced password expiry; session lists; self-registration; SMS or email codes; passkeys and security keys; switching the second step off; reset of the second step by an administrator (slice 42); removing the OAuth scope `roles` (a fix branch, at the earliest 14 days after slice 31 is deployed).

## Domain invariants
- No answer, text or status reveals whether an account exists.
- A reset link works once, for one hour, for one account, and only until the password changes.
- After a password change or reset, nothing issued before it can obtain new tokens: neither a refresh token nor a sign-in cookie.
- Passwords and tokens are never logged or written to the history.
- No member gets a token without the second step, whatever way they sign in.
- The secret is stored encrypted and recovery codes only as hashes; neither is ever logged or shown again after set-up.
- A password reset never switches the second step off or skips it.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-18, Gate 1a: 8 characters, two-factor for every member, defaults 2, 3 and 5 accepted).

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
- **AC-32.16** A password change or reset sends the account an email that says so and what to do if it was not them. It holds neither the password nor a link that signs in.

### Password rules
- **AC-32.8** A new password needs at least 8 characters, may not be the account's email, may not be on a list of common passwords shipped with the application (`password1234` is refused), and needs no particular character types. The list holds the entries of 8 or more characters from a well-known public list with a permissive licence and is compared without regard to case. The page states the rule before the first attempt and says why a password is refused.
- **AC-32.9** An existing password that breaks the rule still signs in. `ADMIN_PASSWORD` on a new installation must meet the rule or the application refuses to start, as today.

### Rate limits
- **AC-32.10** More than 20 sign-in attempts per minute from one IP address: `429` with a readable page. The lockout per account (5 wrong passwords, 5 minutes) stays.
- **AC-32.11** More than 3 reset requests per hour for one address send no further email and show the same page. More than 20 per hour from one IP address: `429`.

### History and privacy
- **AC-32.12** Password changed, password reset and account locked each write one `identity.audit_logs` row with the user id and time.
- **AC-32.13** The account pages carry `no-store`, and a reset token is not sent to other sites through the `Referer` header.
- **AC-32.14** Browser: a user changes the password, signs out and signs in with the new one.

### Two-factor: setting up
- **AC-38.1** Given a signed-in user, when they scan the code (or type the key) and enter a correct code, then the second step is on and 10 recovery codes are shown once, with a way to copy or download them. Without a correct code nothing is switched on.
- **AC-38.2** Given a member without it, whatever their role, when they sign in with the correct password, then they must set it up before they reach the application. This includes every member that exists when the slice is deployed.
- **AC-38.3** Given a session from before the second step was required, then it gets no new token once its access token runs out (15 minutes at most), and the member must sign in and set it up.

### Two-factor: signing in
- **AC-38.4** Given the second step is on, when the password is correct, then a code is asked for and no token is given before it is accepted.
- **AC-38.5** A wrong or already used code is refused and counts towards the account lockout (AC-32.7, AC-32.10). The page gives the same answer for both. Codes one step (30 seconds) early or late are accepted.
- **AC-38.6** A recovery code works once in place of a code; the user is told how many are left and can make 10 new ones, which end the old ones.
- **AC-38.7** Given "Trust this browser for 30 days" is chosen, then that browser is not asked again during that time, until the password changes or the second step is set up again.
- **AC-38.8** Given a password reset by email, then the next sign-in still asks for the second step.

### Two-factor: changing
- **AC-38.9** Moving to a new phone or making new recovery codes needs the password and a current code or recovery code. Nobody can switch the second step off.
- **AC-38.10** Moving it to a new phone signs out the user's other sessions (as AC-32.15) and sends them an email.

### Two-factor: privacy and history
- **AC-38.11** Switched on, moved to a new phone, recovery code used and new recovery codes each write one `identity.audit_logs` row.
- **AC-38.12** The stored secret cannot be read from a copy of the database without the encryption key.
- **AC-38.13** Browser: the E2E administrator sets up the second step, signs out, and signs in with a code. The rest of the E2E suite signs in through the same step.

## Gate 1a decisions (2026-12-18)
1. Password rule: at least 8 characters, no forced character types (human). Acceptable because every member uses two factors (NIST 800-63B).
2. Common-password list: the 8+ character entries of a public list, case-insensitive (recommended default, AC-32.8).
3. Trust this browser for 30 days: yes (recommended default, AC-38.7).
4. Two-factor is required for every member, not only `Owner`, and cannot be switched off (human).
5. A password change or reset sends an email (recommended default, new AC-32.16).

## Notes for Phase 1
- AC-32.2 needs the email to be sent outside the request. The existing outbox belongs to the HR module and to employees and candidates; choose the mechanism at Gate 1b.
- Every E2E test signs in as the administrator, an `Owner`, and every member must use two factors, so the shared sign-in helper needs a code generator and a secret created at run time.
- A member who loses both phone and recovery codes cannot get back in before slice 42 adds the reset. Until then the operator follows a documented manual step, agreed at Gate 1b.
- Delivery (human, 2026-12-18): two serial `backend-dev` runs with fresh contexts, passwords and sessions first, then two-factor; one audit and one gate run for both. If the Gate 1b design exceeds 60 production files, deliver the two parts as separate slices again.
