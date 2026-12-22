# Slice 42: Recovery and company name

Split from slice 34 by the human, 2026-12-18. The moved ACs keep their IDs (`AC-34.n`).

## Goal
A company that has lost its only `Owner`, or a user who has lost their second sign-in step, can get back in, and people asked for bank details can see which company is asking (PRD §14).

## Scope
- Recovery for a tenant that has lost its only `Owner`, and for a user who has lost their second sign-in step.
- The company's name in its emails and portal pages, and its reply-to address, so people asked for bank details can tell who is asking.

## Out of scope
A tenant's own sending address, logo or colours; a tenant setting its own reply-to address; recovery without the platform administrator.

## Domain invariants
- A platform administrator appoints an owner only by invitation, never directly, and here only in the case of AC-34.17.
- Recovery gives the platform administrator no access to a tenant's HR data.

## Depends on
Slice 34 (platform pages, tenant's page, first-owner invitation), slice 33 (invitations, Members page) and slice 32 (second sign-in step).

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-22, Gate 1a; drafted 2026-12-16 as part of slice 34).

### Owner recovery
- **AC-34.17** Given a tenant whose owners can no longer act (the only one has left and their mailbox is closed), when the administrator invites a replacement `Owner` and gives a reason, then the invitation is sent and the reason is kept in the history. Without a reason it is refused. It is allowed while the tenant still has owners (the `owner_exists` rule of the first-owner invitation does not apply to it); a tenant without any owner keeps the first-owner invitation of slice 34.
- **AC-34.18** All current owners are told by email when a replacement is invited, and the tenant's Members page shows the invitation like any other, so an owner who is still there can revoke it. Nothing else changes: the current owners keep their rights, and the administrator gets no access to HR data.
- **AC-34.24** Given a user who has lost their phone and their recovery codes, when the administrator picks them from a tenant's member list on the tenant's platform page and resets the second step with a reason, then the user's sessions end, they are told by email, the history keeps the reason, and the next sign-in with the password asks the user to set it up again. The account is global, so the reset applies in every tenant the user belongs to. Without a reason it is refused; administrators cannot reset their own account.

### Company name
- **AC-34.19** Emails to candidates and employees name the company: the sender's display name is the company's name alone (`Acme Ltd <address>`), and the predefined sign-off says the company's name instead of "The HR team". The sending address stays the platform's own. Account emails (password, two-factor, invitations) keep the platform's sender.
- **AC-34.20** The platform administrator sets or clears an optional reply-to address (one email address, any domain) on the tenant's platform page; the tenant cannot set it. Given a reply-to address, then replies to the tenant's emails go there. Without one the emails have none, as today.
- **AC-34.21** The candidate, H&S and invitation pages show the company's name at the top. A link that is unknown, expired or not available names no company.
- **AC-34.22** The predefined Default layout signs off with a `{{CompanyName}}` placeholder; every tenant's Default layout that was never edited gets it. Wording a tenant has edited is not changed by this slice; the template editor offers `{{CompanyName}}` as a placeholder.

### History
- **AC-42.1** (from AC-34.14) Reply-to address changed and replacement owner invited (with reason) each write one `identity.audit_logs` row.

## Decisions at Gate 1a (human, 2026-12-22)
1. The platform administrator sets the reply-to address, not the tenant.
2. The two-factor reset is done from the tenant's member list on the platform page and applies to the global account.
3. A replacement owner can be invited while owners still exist, with a reason.
4. The sender's display name is the company's name alone.
5. Unedited Default layouts get `{{CompanyName}}`; edited ones stay. The slice is kept whole.
