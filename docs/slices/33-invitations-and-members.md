# Slice 33: Invitations and members

## Goal
A tenant manages its own people: invite by email with a role, see who has access, change a role and remove access (PRD §14).

## Scope
- `TenantInvitation`: email, role, token hash, expiry, status `Pending` / `Accepted` / `Revoked`.
- Invite, resend, revoke, list; accept as an existing user or with a new account.
- Members: list, change between system roles, remove, leave.
- UI: a "Members" page and a public invitation page `/invite/{token}`.

## Out of scope
Custom roles (slice 35; the same screens then offer them); inviting several people at once; display names for users (members are shown by email); transferring data on removal; joining automatically by email domain; invitation wording in the tenant's email templates (fixed wording in the Identity module).

## Domain invariants
- A tenant that has an `Owner` always keeps at least one. Removing, demoting and leaving are checked under a lock on the tenant row.
- Nobody can give a role with a permission they do not hold. Only an `Owner` can invite, appoint, demote or remove an `Owner`.
- Only the SHA-256 hash of an invitation token is stored. "Expired" is derived on read.
- Status changes go through a `Stateless` machine; `Accepted` and `Revoked` are final.
- One open invitation per tenant and email; one active membership per tenant and user.
- The invitation link goes only to the invited address. It is never shown to the inviter: whoever holds it can create the account for that address.

## Acceptance Criteria

Status: **DRAFT** (2026-12-16; confirm at this slice's Gate 1a).

### Inviting
- **AC-33.1** Given `members.invite`, when a member invites an email with a role, then the invitation is `Pending` for 7 days and the email with the link is sent, naming the tenant and the role.
- **AC-33.2** Given email is off or the send fails, then `502`, and no invitation is saved.
- **AC-33.3** Given an active member with that email (ignoring case and spaces), then `409` under `errors.email`. Given a `Pending` invitation for it, expired or not, then `409` with the advice to resend it.
- **AC-33.4** Given a role with permissions the inviter lacks, or `Owner` when the inviter is not one, then `403`. Given a role of another tenant, then `400` under `errors.roleId`.
- **AC-33.5** Resending replaces the token and starts 7 new days; the earlier link stops working. If the send fails, the earlier link keeps working.
- **AC-33.6** Revoking a pending invitation ends its link. Revoking or resending an accepted or revoked one is `409`.
- **AC-33.7** Nothing tells the inviter whether the email already has an account or belongs to another tenant.

### Accepting
- **AC-33.8** Given a valid link and no account, when the visitor sets a password that meets the rules, then account and membership are created together, the email counts as confirmed, and they can sign in.
- **AC-33.9** Given a valid link and an existing account, when its owner signs in and accepts, then the membership is added and their other tenants are unchanged. No password can be set through the link.
- **AC-33.10** Given someone signed in with another email, then `403` with reason `wrong_account` and the advice to sign out; the invitation stays `Pending`.
- **AC-33.11** An unknown token is `404`. An expired, revoked or used one is `403` with a reason, without naming the tenant.
- **AC-33.12** Two acceptances at the same moment create one account and one membership. An acceptance racing a revocation ends in one of the two states, never both.
- **AC-33.13** Given a suspended or expired tenant, then accepting is refused as in AC-29.26, with a page that advises contacting the company, and the invitation stays `Pending`.
- **AC-33.14** The public invitation endpoints use the rate limits per link and per IP address, carry `no-store`, and are added to the test of approved public routes.

### Members
- **AC-33.15** Given `members.read`, then the page lists active members (email, role, since when) and open invitations (email, role, invited by, expiry or "Expired").
- **AC-33.16** Given `members.manage`, when a member's role is changed or a member is removed, then it applies to their next request. Their account and other tenants are unchanged, and history entries they wrote are kept.
- **AC-33.17** Given the last `Owner`, then removing, demoting or leaving is `409` with reason `last_owner`. Two owners removing or demoting each other at the same moment leave one.
- **AC-33.18** A removed member can be invited again and becomes a member again.
- **AC-33.19** Any member can leave a tenant themselves, within AC-33.17.

### History and access
- **AC-33.20** Invited, resent, revoked, accepted, role changed, removed and left each write one `identity.audit_logs` row with tenant, actor and subject.
- **AC-33.21** Members and invitations of another tenant are `404`. Without the permission `403`; not signed in `401`.
- **AC-33.22** Browser: the owner opens Members, sees themselves as the last owner without a way to remove themselves, and gets a clear message when email is switched off. The E2E stack sends no email, so accepting is covered by integration tests (the recording sender holds the link) and component tests.

## Open questions for Gate 1a
1. Should the link go by email only, without a "copy link" button as candidates have? Default: yes, because a copied link would let the inviter create an account in someone else's name.
2. Is 7 days right? Default: yes.
3. Are members shown by email only, without names? Default: yes for now.

## Before the first outside customer
No browser test accepts an invitation, because the E2E stack sends no email. The human accepts one invitation by hand with a real email address, once for a new account and once for an existing one.
