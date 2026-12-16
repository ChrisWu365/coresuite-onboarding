# Slice 37: Tenant status and screens

## Goal
A tenant can be on trial, past due, suspended or expired, and everyone who meets it sees the right thing: members, candidates, employees and the email worker. Users with several tenants can switch (PRD §14; split from slice 29, human, 2026-12-16).

## Scope
- `Status` and nullable `ExpiresAt` on `Tenant`, checked in the central guard of slice 29 for signed-in requests, portal links and the email worker.
- UI: a tenant switcher, a past-due banner, a blocked page and a neutral portal page.

## Out of scope
Changing status or expiry in the UI (slice 34; until then only tests do); billing, payment webhooks, subscription plans, and any background job that expires tenants; the company's name on portal pages (slice 34).

## Domain invariants
- Status and expiry are checked in the guard only, never in a handler or another entity.
- `Tenant.Status` changes only through its `Stateless` machine: `Trial` -> `Active`; `Active` <-> `PastDue`; `Trial` / `Active` / `PastDue` -> `Suspended`; `Suspended` -> `Active`.
- A tenant has access when its status is `Trial`, `Active` or `PastDue`, and `ExpiresAt` is null or in the future. Expiry is derived on read; nothing writes it.

## Acceptance Criteria

Status: **DRAFT** (2026-12-16; confirm at this slice's Gate 1a). Criteria moved from slice 29 keep their IDs. Rules marked "default" are approved.

### Status
- **AC-37.1** Existing tenants become `Active` without an expiry date; nothing changes for their users.
- **AC-29.12** `Trial`, `Active` and `PastDue` with no expiry or a future one: access. `Suspended`: `403` with reason `tenant_suspended`. Otherwise, `ExpiresAt` reached: `403` with reason `tenant_expired`. A refused request runs no handler and changes nothing.
- **AC-29.13** A `PastDue` tenant keeps full access and the admin pages show a warning banner (default).
- **AC-29.14** A transition the machine does not allow is refused and leaves the status unchanged.
- **AC-37.2** A status change or a reached expiry applies to the next request, without signing in again.
- **AC-37.3** `GET /api/admin/me` adds each tenant's status and whether it is accessible, also for a blocked tenant. Someone who is not a member gets `tenant_forbidden` and never learns the status.

### Portal links
- **AC-29.26** Given a suspended or expired tenant, when one of its links is opened or used, including "send me a new link", then `403` with reason `unavailable`, and the page reads "This page is not available right now. Please contact your employer." It does not mention suspension or payment, and nothing is saved (default).
- **AC-29.27** Given the tenant has access again, then the same links work again if they have not expired meanwhile.

### Background email
- **AC-29.29** Given a suspended or expired tenant, then its queued emails stay `Pending` with no attempt counted, and are sent after access returns (default). Jobs of other tenants are not delayed by them.

### Screens
- **AC-29.31** A user with several tenants chooses in the sidebar; switching opens the dashboard and shows nothing loaded for the previous tenant. The choice is kept per browser tab and survives a reload.
- **AC-37.4** A user with one tenant sees no switcher.
- **AC-29.32** A user whose tenant is suspended or expired sees a page that says so, with sign out and, if they have another tenant, the switcher. A user with no tenant sees "You do not belong to a company yet."
- **AC-37.5** Browser: the existing E2E suite passes. No screen can change a status or add a tenant yet, so the banner, blocked page and switcher are covered by component and integration tests here and in the browser by AC-34.16.

## Open questions for Gate 1a
1. Does an expired tenant behave exactly like a suspended one, portal links and emails included? Default: yes.
