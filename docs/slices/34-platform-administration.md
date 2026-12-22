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

Status: **CONFIRMED** (human, 2026-12-22, Gate 1a: all defaults below).

### Access
- **AC-34.1** The `ADMIN_EMAIL` account is platform administrator and `Owner` of the first tenant, as two separate rights: losing one keeps the other. The platform right is given once, when it is introduced or at first set-up, and a restart does not give it back (AC-29.34).
- **AC-34.2** Given a platform administrator who is not a member of tenant A, when they call any admin endpoint for A, then `403` `tenant_forbidden`, the same as anyone else.
- **AC-34.3** Given a tenant `Owner` without the platform right, then every platform endpoint is `403` and the pages are not shown. Not signed in `401`.
- **AC-34.4** The platform right is checked on each request, so taking it away applies at once.
- **AC-34.23** A platform administrator must use two-factor sign-in, with the rules slice 32 has for an `Owner`.
- **AC-34.25** The platform pages work for a platform administrator who is a member of no tenant, or whose only tenant is suspended or expired; the tenant gate does not block them. (Added at Gate 1a, 2026-12-22.)

### Creating a tenant
- **AC-34.5** Given a name, a status (`Trial` or `Active`) and an optional expiry date, when a tenant is created, then it has the three system roles and all predefined email templates, and no members, sites, people or other templates.
- **AC-34.6** An empty name, a name in use (ignoring case) or an expiry in the past is refused with the field named, and nothing is created.
- **AC-34.7** Given a failure part way, then no usable tenant is left behind and creating it again succeeds.
- **AC-34.8** The administrator invites the first `Owner` by email from the tenant's page, with the rules of slice 33. If the email fails, the tenant stays and the invitation can be sent again. Once the tenant has an `Owner`, its own members invite people; the one exception comes with slice 42 (AC-34.17).
- **AC-34.26** Until the tenant has an `Owner`, the administrator sees its pending `Owner` invitation (email, expiry or "Expired") and can resend or revoke it (AC-33.5, AC-33.6). Once it has an `Owner`, inviting, resending and revoking from the platform are `409` with reason `owner_exists`. Inviting into a suspended or expired tenant is `409`. (Added at Gate 1a, 2026-12-22.)

### Managing
- **AC-34.9** The list shows name, status, expiry, created date and number of active members, and nothing about the people employed there.
- **AC-34.10** Suspending needs a reason (other status changes take an optional note) and applies to the next request, portal links and emails included (AC-29.12, AC-29.26, AC-29.29). Reactivating restores access with all data unchanged and always makes the tenant `Active`, also one that was `Trial` before.
- **AC-34.11** Only allowed status changes are offered; any other is `409`. Allowed: `Trial` → `Active` / `Suspended`; `Active` → `PastDue` / `Suspended`; `PastDue` → `Active` / `Suspended`; `Suspended` → `Active`. The administrator sets `PastDue` by hand (no billing).
- **AC-34.12** Setting, changing or clearing the expiry date applies at once. The date is the last day with access, in `Pacific/Auckland`. A date before today (NZ) is refused under `errors.expiresOn`; today is allowed.
- **AC-34.27** Renaming refuses an empty name or one in use by another tenant (ignoring case) under `errors.name`. (Added at Gate 1a, 2026-12-22.)
- **AC-34.13** Two administrators changing the same tenant at the same moment: the second gets `409` with the advice to reload.
- **AC-34.14** Created, renamed, status changed (with reason), expiry changed and owner invited each write one `identity.audit_logs` row.

### The second customer
- **AC-34.15** Integration test: create a tenant, invite and accept its `Owner`, add a site, invite a candidate and finish the onboarding through the portal. The first tenant's lists, counts, emails and history stay unchanged throughout.
- **AC-34.16** Browser: the administrator creates a tenant, sees it in the list, suspends and reactivates it; the first tenant keeps working.

## Before the first outside customer
Not part of this slice's code: the launch checklist in PRD §14.

## Decisions at Gate 1a (human, 2026-12-22)
1. No platform administrators other than `ADMIN_EMAIL` now. The right is stored on the account, not in configuration, and has no screen.
2. Reactivating a suspended tenant always makes it `Active`.
3. A reason is required for suspending; other status changes take an optional note. Each change writes one history row with it.
4. No per-employee count: the list shows active members only (AC-34.9).
5. The expiry date is the last day with access, NZ time; a date before today is refused.

## Notes for Phase 1
- Split by the human on 2026-12-18: AC-34.17 to 34.22 and 34.24 moved to slice 42 and keep their IDs. Both ship before the first outside customer.
