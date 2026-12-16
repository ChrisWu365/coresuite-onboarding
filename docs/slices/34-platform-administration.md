# Slice 34: Platform administration

## Goal
The operator of CoreSuite creates and manages customer companies. After this slice a second customer can use the product (PRD §14).

## Scope
- A platform administrator right, separate from every tenant role, with its own API area and pages.
- Create a tenant, invite its first `Owner`, rename it, change its status and its expiry date.
- Everything a new tenant needs to start: system roles and predefined email templates.
- The company's name in its emails and portal pages, and its reply-to address, so people asked for bank details can tell who is asking.
- Recovery for a tenant that has lost its only `Owner`, and for a user who has lost their second sign-in step.

## Out of scope
Self-service sign-up; billing, plans and usage limits; deleting or exporting a tenant; signing in as a customer; any view of a customer's HR data; managing platform administrators in the UI.

## Domain invariants
- A platform administrator has no access to a tenant's HR data unless they are also a member of it.
- The status changes only through the tenant's state machine.
- A tenant is usable only when its set-up is complete.
- A platform administrator appoints an owner only by invitation, never directly, and only in the cases of AC-34.8 and AC-34.17.

## Acceptance Criteria

Status: **DRAFT** (2026-12-16; confirm at this slice's Gate 1a).

### Access
- **AC-34.1** The `ADMIN_EMAIL` account is platform administrator and `Owner` of the first tenant, as two separate rights: losing one keeps the other. The platform right is given once, when it is introduced or at first set-up, and a restart does not give it back (AC-29.34).
- **AC-34.2** Given a platform administrator who is not a member of tenant A, when they call any admin endpoint for A, then `403` `tenant_forbidden`, the same as anyone else.
- **AC-34.3** Given a tenant `Owner` without the platform right, then every platform endpoint is `403` and the pages are not shown. Not signed in `401`.
- **AC-34.4** The platform right is checked on each request, so taking it away applies at once.
- **AC-34.23** A platform administrator must use two-factor sign-in, with the rules slice 38 has for an `Owner`.

### Creating a tenant
- **AC-34.5** Given a name, a status (`Trial` or `Active`) and an optional expiry date, when a tenant is created, then it has the three system roles and all predefined email templates, and no members, sites, people or other templates.
- **AC-34.6** An empty name, a name in use (ignoring case) or an expiry in the past is refused with the field named, and nothing is created.
- **AC-34.7** Given a failure part way, then no usable tenant is left behind and creating it again succeeds.
- **AC-34.8** The administrator invites the first `Owner` by email from the tenant's page, with the rules of slice 33. If the email fails, the tenant stays and the invitation can be sent again. Once the tenant has an `Owner`, its own members invite people; the one exception is AC-34.17.

### Managing
- **AC-34.9** The list shows name, status, expiry, created date and number of active members, and nothing about the people employed there.
- **AC-34.10** Suspending needs a reason and applies to the next request, portal links and emails included (AC-29.12, AC-29.26, AC-29.29). Reactivating restores access with all data unchanged.
- **AC-34.11** Only allowed status changes are offered; any other is `409`.
- **AC-34.12** Setting, changing or clearing the expiry date applies at once. The date is the last day with access, in `Pacific/Auckland`.
- **AC-34.13** Two administrators changing the same tenant at the same moment: the second gets `409` with the advice to reload.
- **AC-34.14** Created, renamed, reply-to address changed, status changed (with reason), expiry changed, owner invited and replacement owner invited (with reason) each write one `identity.audit_logs` row.

### Owner recovery
- **AC-34.17** Given a tenant whose owners can no longer act (the only one has left and their mailbox is closed), when the administrator invites a replacement `Owner` and gives a reason, then the invitation is sent and the reason is kept in the history. Without a reason it is refused.
- **AC-34.18** All current owners are told by email when a replacement is invited, and the tenant's Members page shows the invitation like any other, so an owner who is still there can revoke it. Nothing else changes: the current owners keep their rights, and the administrator gets no access to HR data.
- **AC-34.24** Given a user who has lost their phone and their recovery codes, when the administrator resets the second step with a reason, then the user's sessions end, they are told by email, the history keeps the reason, and the next sign-in with the password asks an `Owner` to set it up again.

### Company name
- **AC-34.19** Emails to candidates and employees name the company: in the sender's display name, and in the predefined sign-off instead of "The HR team". The sending address stays the platform's own.
- **AC-34.20** Given a reply-to address, then replies to the tenant's emails go there. Without one the emails have none, as today.
- **AC-34.21** The candidate, H&S and invitation pages show the company's name at the top. A link that is unknown, expired or not available names no company.
- **AC-34.22** Wording a tenant has edited is not changed by this slice; the template editor offers the company name as a placeholder.

### The second customer
- **AC-34.15** Integration test: create a tenant, invite and accept its `Owner`, add a site, invite a candidate and finish the onboarding through the portal. The first tenant's lists, counts, emails and history stay unchanged throughout.
- **AC-34.16** Browser: the administrator creates a tenant, sees it in the list, suspends and reactivates it; the first tenant keeps working.

## Before the first outside customer
Not part of this slice's code: the launch checklist in PRD §14.

## Open questions for Gate 1a
1. Are platform administrators other than `ADMIN_EMAIL` needed now? Default: no.
2. Is the expiry date the last day with access, New Zealand time? Default: yes.
3. Does the platform administrator set the reply-to address, not the tenant? Default: yes for now.
4. Will customers pay per employee? If so, AC-34.9 also shows the number of active employees. Default: no.

## Notes for Phase 1
- The slice has grown to 24 criteria. At Gate 1b, propose a split if needed: tenants and first owner first, then recovery and company name; both before the first outside customer.
