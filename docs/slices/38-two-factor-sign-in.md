# Slice 38: Two-factor sign-in

## Goal
A stolen password alone does not open a company's bank, IRD and health data (PRD §14; decided by the human, 2026-12-16). Delivered after slice 32 and before anyone outside the first business is invited.

## Scope
- A second step at sign-in with a code from an authenticator app (TOTP), using ASP.NET Core Identity's own support.
- Required for every `Owner`; optional for other members. Slice 34 requires it for platform administrators as well.
- Recovery codes, and turning the second step on, off and over to a new phone on the account pages.

## Out of scope
SMS or email codes; passkeys and security keys; single sign-on; a tenant rule that requires it for all members; reset by an administrator (slice 34).

## Domain invariants
- Someone who must use two factors gets no token without the second step, whatever way they sign in.
- The secret is stored encrypted and recovery codes only as hashes; neither is ever logged or shown again after set-up.
- A password reset never switches the second step off or skips it.

## Acceptance Criteria

Status: **DRAFT** (2026-12-16; confirm at this slice's Gate 1a).

### Setting up
- **AC-38.1** Given a signed-in user, when they scan the code (or type the key) and enter a correct code, then the second step is on and 10 recovery codes are shown once, with a way to copy or download them. Without a correct code nothing is switched on.
- **AC-38.2** Given an `Owner` without it, when they sign in with the correct password, then they must set it up before they reach the application. This includes the owners that exist when the slice is deployed.
- **AC-38.3** Given a member becomes an `Owner` while signed in, then they must set it up when their access token runs out (15 minutes at most).

### Signing in
- **AC-38.4** Given the second step is on, when the password is correct, then a code is asked for and no token is given before it is accepted.
- **AC-38.5** A wrong or already used code is refused and counts towards the lockout of slice 32. The page gives the same answer for both. Codes one step (30 seconds) early or late are accepted.
- **AC-38.6** A recovery code works once in place of a code; the user is told how many are left and can make 10 new ones, which end the old ones.
- **AC-38.7** Given "Trust this browser for 30 days" is chosen, then that browser is not asked again during that time, until the password changes or the second step is set up again.
- **AC-38.8** Given a password reset by email, then the next sign-in still asks for the second step.

### Changing
- **AC-38.9** Switching it off, moving to a new phone or making new recovery codes needs the password and a current code or recovery code. An `Owner` can replace it but not switch it off.
- **AC-38.10** Switching it off or replacing it signs out the user's other sessions (as AC-32.15) and sends them an email.

### Privacy and history
- **AC-38.11** Switched on, switched off, replaced, recovery code used and new recovery codes each write one `identity.audit_logs` row.
- **AC-38.12** The stored secret cannot be read from a copy of the database without the encryption key.
- **AC-38.13** Browser: the E2E administrator sets up the second step, signs out, and signs in with a code. The rest of the E2E suite signs in through the same step.

## Open questions for Gate 1a
1. May users trust a browser for 30 days? Default: yes; being asked every morning makes people look for ways around it.
2. Should `Admin` members, who also see sensitive details, be required too? Default: optional for now.

## Notes for Phase 1
- Every E2E test signs in as the administrator, an `Owner`, so the shared sign-in helper needs a code generator and a secret created at run time.
- An `Owner` who loses both phone and recovery codes cannot get back in before slice 34 adds the reset. Until then the operator follows a documented manual step, agreed at Gate 1b.
