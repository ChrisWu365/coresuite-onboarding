# Slice 29: Tenants and access

## Goal
Every administrator belongs to one or more tenants (customer companies), and every admin request names its tenant and is checked against that membership (PRD §14). The existing business becomes the first tenant with no change in daily use. The data itself is separated in slice 39.

## Scope
- `Tenant` (name) and `TenantMember` (user to tenant, many to many) in the Identity module. Users stay global.
- One default tenant, named "A Company" (human, 2026-12-16); every existing administrator becomes a member.
- One central `TenantAccessGuard` that decides whether a signed-in user may work in a tenant. Slice 39 uses it for portal links and the email worker, slice 37 adds the status check to it.
- The first administrator's rights are given once, at first set-up, with a documented way to restore a locked-out administrator.
- The tenant id on log entries of admin requests.
- UI: the API client sends the user's tenant. Nothing else changes on screen.

## Out of scope
The tenant column, filters, portal links and background email (slice 39); row-level security (slice 30); tenant status, expiry, banner, blocked pages and the switcher (slice 37); roles and permissions (slice 31, the single `Admin` policy stays until then); creating or renaming a tenant (slice 34); billing; subdomains or custom domains.

## Domain invariants
- A tenant is never deleted.
- Membership is read from the database on every admin request, never from the token.

## Design constraints (human, 2026-12-16)
- `Finbuckle.MultiTenant` from NuGet, with its `AspNetCore` and (slice 39) `EntityFrameworkCore` companion packages, all pinned to 10.2.2. The pin is raised on purpose, for example for a security fix, and stays below 11: v11 requires accepting a maintenance-fee agreement and needs a new human decision.
- The tenant of a signed-in request is a request header checked against membership on every request, not a token claim, so switching is immediate and a removed member loses access at once.

## Acceptance Criteria

Status: **CONFIRMED** (human, Gate 1a, 2026-12-17, with AC-29.38 to AC-29.42 added that day). Split at Gate 1b (human, 2026-12-17): the data isolation criteria moved to slice 39 and keep their IDs. Tenant status, expiry and the switcher are in slice 37.

### First tenant and administrators
- **AC-29.5** Every existing user with the `Admin` role is a member of the default tenant. On a new installation the `ADMIN_EMAIL` account is. Restarting the application creates no second tenant or membership.
- **AC-29.34** These rights are given once, at first set-up. Given the `ADMIN_EMAIL` account has lost its membership or its administrator right, when the application restarts, then it does not get it back (today every start grants the `Admin` role again).
- **AC-29.38** (added 2026-12-17) Given an installation that has been set up, when the application restarts with a different `ADMIN_EMAIL`, then no account is created and nobody gets a right. An administrator who is locked out is restored with a command on the server, documented in `deploy/README.md`.

### Resolving the tenant
- **AC-29.7** Given a member of a tenant who names that tenant, when they call an admin endpoint, then it works as before and sees that tenant only.
- **AC-29.8** Given a signed-in user who names no tenant, then `403` with reason `tenant_required`. Given an unknown tenant or one they do not belong to, then `403` with reason `tenant_forbidden`, identical in both cases.
- **AC-29.9** `GET /api/admin/me` works without a tenant and lists the user's tenants (id and name) and no others.
- **AC-29.10** Given a member whose membership is removed, then their next request for that tenant is `403` `tenant_forbidden`, with the same access token.
- **AC-29.11** Not signed in stays `401`, whatever tenant is named. The health check, sign-in and token endpoints need no tenant.

### Operation
- **AC-29.37** Log entries written while handling a tenant's request, portal link or email carry the tenant id, never its name. (Here: admin requests. Portal links and emails: AC-39.1.)

### Screens
- **AC-29.30** The existing users work as before: the application uses their tenant without asking.
- **AC-29.41** (added 2026-12-17) Until the switcher of slice 37, a user with several tenants works in the first one by name, and a user with none sees "You do not belong to a company yet." instead of failed pages. No screen can create either case yet, so component tests cover them.
- **AC-29.42** (added 2026-12-17) A page left open during the deploy sends no tenant, so its requests are refused (AC-29.8) until it is reloaded once. The server never guesses the tenant.
- **AC-29.33** Browser: the complete existing E2E suite passes on a new installation. (Reworded 2026-12-17: that suite starts with an empty database. Migrated data is proven by AC-29.1 to AC-29.4 and by the rehearsal below.)

## Before deploying
Slice 36 must be live first: the deploy makes a backup, and a rollback does not revert the database (`deploy/README.md`). Deploy outside working hours: the administrators save their work first and reload the page afterwards (AC-29.42).
