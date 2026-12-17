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

Status: **CONFIRMED** (human, Gate 1a, 2026-12-17, with AC-37.6 to AC-37.12 added that day; AC-37.13 added at Gate 1b, 2026-12-17). Criteria moved from slice 29 keep their IDs. Rules marked "default" are approved.

### Status
- **AC-37.1** Existing tenants become `Active` without an expiry date; nothing changes for their users.
- **AC-29.12** `Trial`, `Active` and `PastDue` with no expiry or a future one: access. `Suspended`: `403` with reason `tenant_suspended`. Otherwise, `ExpiresAt` reached: `403` with reason `tenant_expired`. A refused request runs no handler and changes nothing.
- **AC-29.13** A `PastDue` tenant keeps full access and the admin pages show a warning banner (default).
- **AC-29.14** A transition the machine does not allow is refused and leaves the status unchanged.
- **AC-37.2** A status change or a reached expiry applies to the next request, without signing in again.
- **AC-37.3** `GET /api/admin/me` adds each tenant's status and whether it is accessible, also for a blocked tenant. Someone who is not a member gets `tenant_forbidden` and never learns the status.
- **AC-37.6** (added 2026-12-17) Given a tenant that is both suspended and expired, then the reason is `tenant_suspended`. The moment of `ExpiresAt` itself already counts as expired.

### Portal links
- **AC-29.26** Given a suspended or expired tenant, when one of its links is opened or used, including "send me a new link", then `403` with reason `unavailable`, and the page reads "This page is not available right now. Please contact your employer." It does not mention suspension or payment, and nothing is saved (default).
- **AC-29.27** Given the tenant has access again, then the same links work again if they have not expired meanwhile.
- **AC-37.7** (added 2026-12-17) Given a candidate or employee with the page open when access ends, then their next action shows the same page as AC-29.26 and nothing of it is saved. An unknown link stays `404`, as today.

### Background email
- **AC-29.29** Given a suspended or expired tenant, then its queued emails stay `Pending` with no attempt counted, and are sent after access returns (default). Jobs of other tenants are not delayed by them.
- **AC-37.8** (added 2026-12-17) The start-up work (email templates, email fingerprints) still covers suspended and expired tenants, so their data is complete when access returns.

### Screens
- **AC-29.31** A user with several tenants chooses in the sidebar; switching opens the dashboard and shows nothing loaded for the previous tenant. The choice is kept per browser tab and survives a reload.
- **AC-37.4** A user with one tenant sees no switcher.
- **AC-29.32** A user whose tenant is suspended or expired sees a page that says so, with sign out and, if they have another tenant, the switcher. A user with no tenant sees "You do not belong to a company yet."
- **AC-37.9** (added 2026-12-17) A new browser tab opens in the company used last in this browser, so a record opened in a new tab is found. Without an earlier choice, or when the user is no longer a member of it, the application opens the first company by name that is accessible, or the first by name if none is.
- **AC-37.10** (added 2026-12-17) Given a member with a page open when access ends, then their next request replaces the page with the blocked page; what they had typed and not saved is lost. The blocked page has "Check again", which opens the application once access has returned.
- **AC-37.11** (added 2026-12-17) The past-due banner is shown to every member on every admin page and cannot be closed. It appears and disappears at the next page load at the latest.
- **AC-37.12** (added 2026-12-17) The switcher also lists the user's blocked companies, marked as such. Choosing one opens its blocked page.
- **AC-37.13** (added 2026-12-17) The page for a user without a company also has "Check again" (as AC-37.10).
- **AC-37.5** Browser: the existing E2E suite passes. No screen can change a status or add a tenant yet, so the banner, blocked page and switcher are covered by component and integration tests here and in the browser by AC-34.16.

## Decisions at Gate 1a (human, 2026-12-17: all defaults)
1. Does an expired tenant behave exactly like a suspended one, portal links and emails included? Default: yes.
2. Does a new browser tab open the company used last in this browser (AC-37.9)? Default: yes.
3. Does the blocked page replace an open page at once, although unsaved input is lost (AC-37.10)? Default: yes.
4. Is the past-due banner shown to every member, without a way to close it (AC-37.11)? Default: yes.
5. Is there no warning before the expiry date? Default: yes, no warning; only the expiry itself has an effect.
