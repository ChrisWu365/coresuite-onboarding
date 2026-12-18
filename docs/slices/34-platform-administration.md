# Slice 34: Platform administration

## Goal
The operator of CoreSuite creates and manages customer companies. After this slice a second company can work on the same installation; slice 42 completes what the first outside customer needs (PRD §14).

## Scope
- A platform administrator right, separate from every tenant role, with its own API area and pages.
- Create a tenant, invite its first `Owner`, rename it, change its status and its expiry date.
- Everything a new tenant needs to start: system roles and predefined email templates.

## Out of scope
Owner recovery, reset of the second sign-in step, company name in emails and portals, reply-to address (all slice 42); self-service sign-up; billing, plans and usage limits; deleting or exporting a tenant; signing in as a customer; any view of a customer's HR data; managing platform administrators in the UI.

## Domain invariants
- A platform administrator has no access to a tenant's HR data unless they are also a member of it.
- The status changes only through the tenant's state machine.
- A tenant is usable only when its set-up is complete.
- A platform administrator appoints an owner only by invitation, never directly, and only in the case of AC-34.8 (slice 42 adds AC-34.17).

## Acceptance Criteria

Status: **DRAFT** (2026-12-16; confirm at this slice's Gate 1a).

### Access
- **AC-34.1** The `ADMIN_EMAIL` account is platform administrator and `Owner` of the first tenant, as two separate rights: losing one keeps the other. The platform right is given once, when it is introduced or at first set-up, and a restart does not give it back (AC-29.34).
- **AC-34.2** Given a platform administrator who is not a member of tenant A, when they call any admin endpoint for A, then `403` `tenant_forbidden`, the same as anyone else.
- **AC-34.3** Given a tenant `Owner` without the platform right, then every platform endpoint is `403` and the pages are not shown. Not signed in `401`.
- **AC-34.4** The platform right is checked on each request, so taking it away applies at once.
- **AC-34.23** A platform administrator must use two-factor sign-in, with the rules slice 32 has for an `Owner`.

### Creating a tenant
- **AC-34.5** Given a name, a status (`Trial` or `Active`) and an optional expiry date, when a tenant is created, then it has the three system roles and all predefined email templates, and no members, sites, people or other templates.
- **AC-34.6** An empty name, a name in use (ignoring case) or an expiry in the past is refused with the field named, and nothing is created.
- **AC-34.7** Given a failure part way, then no usable tenant is left behind and creating it again succeeds.
- **AC-34.8** The administrator invites the first `Owner` by email from the tenant's page, with the rules of slice 33. If the email fails, the tenant stays and the invitation can be sent again. Once the tenant has an `Owner`, its own members invite people; the one exception comes with slice 42 (AC-34.17).

### Managing
- **AC-34.9** The list shows name, status, expiry, created date and number of active members, and nothing about the people employed there.
- **AC-34.10** Suspending needs a reason and applies to the next request, portal links and emails included (AC-29.12, AC-29.26, AC-29.29). Reactivating restores access with all data unchanged.
- **AC-34.11** Only allowed status changes are offered; any other is `409`.
- **AC-34.12** Setting, changing or clearing the expiry date applies at once. The date is the last day with access, in `Pacific/Auckland`.
- **AC-34.13** Two administrators changing the same tenant at the same moment: the second gets `409` with the advice to reload.
- **AC-34.14** Created, renamed, status changed (with reason), expiry changed and owner invited each write one `identity.audit_logs` row.

### The second customer
- **AC-34.15** Integration test: create a tenant, invite and accept its `Owner`, add a site, invite a candidate and finish the onboarding through the portal. The first tenant's lists, counts, emails and history stay unchanged throughout.
- **AC-34.16** Browser: the administrator creates a tenant, sees it in the list, suspends and reactivates it; the first tenant keeps working.

## Before the first outside customer
Not part of this slice's code: the launch checklist in PRD §14.

## Open questions for Gate 1a
1. Are platform administrators other than `ADMIN_EMAIL` needed now? Default: no.
2. Is the expiry date the last day with access, New Zealand time? Default: yes.
3. Will customers pay per employee? If so, AC-34.9 also shows the number of active employees. Default: no.

## Notes for Phase 1
- Split by the human on 2026-12-18: AC-34.17 to 34.22 and 34.24 moved to slice 42 and keep their IDs. Both ship before the first outside customer.
