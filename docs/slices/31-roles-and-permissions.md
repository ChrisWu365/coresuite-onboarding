# Slice 31: Roles and permissions

## Goal
What a member may do depends on their role in the tenant, checked on the server for every endpoint (PRD §14). Withholding sensitive details is slice 40 (split at Gate 1b, human, 2026-12-17).

## Scope
- Tenant roles in our own tables (ASP.NET Identity role names are global). Three system roles per tenant: `Owner`, `Admin`, `Member`.
- A permission list in code, and one authorization policy mechanism that replaces the single `Admin` policy on all admin controllers.
- UI: pages, menu items and actions follow the member's permissions.

## Out of scope
Inviting members and changing their role (slice 33); custom roles (slice 35); several roles per member; rules per site or per record; a history entry each time details are revealed; platform administration (slice 34).

## Permissions

| Permission | Allows | Member | Admin | Owner |
|---|---|---|---|---|
| `candidates.read`, `employees.read`, `contracts.read`, `contract_templates.read`, `hs.read`, `sites.read`, `emails.read` | See the area | yes | yes | yes |
| `candidates.manage`, `employees.manage`, `contracts.manage`, `contract_templates.manage`, `hs.manage`, `sites.manage`, `emails.manage` | Every change in the area | no | yes | yes |
| `sensitive_data.read` | IRD number, bank account, tax code, KiwiSaver, date of birth, address, visa expiry (the date and whether it has passed), signer IP, and personal documents | no | yes | yes |
| `health.read` | Health answers and the topics to follow up | no | yes | yes |
| `pay.read` | Pay rates, wherever they appear | no | yes | yes |
| `members.read` | See members and invitations | no | yes | yes |
| `members.invite`, `members.manage` | Invite; change a role or remove | no | yes | yes |
| `roles.manage` | Custom roles (slice 35) | no | no | yes |

`emails` covers the outbox and the email templates. A `manage` permission includes the `read` permission of its area and nothing else, so a tenant can have a "Payroll" role without health answers, or a recruiter without bank details. Approving a candidate needs `candidates.manage` and all three of the permissions for details, because approving means checking them and confirming the pay rate. Activating a candidate needs `candidates.manage` and `sensitive_data.read`, because it is refused for an expired visa (AC-31.26, slice 40, 2026-12-18).

## Domain invariants
- A member has exactly one role per tenant, and it belongs to the same tenant.
- `Owner` holds every permission, including ones added later. The permissions of system roles live in code, so a new permission needs no data change.
- System roles cannot be changed or deleted.
- Permissions are read on each request, never stored in the token.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-17, Gate 1a: the table and all criteria, with "yes" to the five questions at the end).

### Roles
- **AC-31.1** Every tenant has the three system roles; a new tenant gets them when it is created. Existing members of the default tenant become `Owner`, and nobody loses access they had.
- **AC-31.2** A change or delete of a system role is refused in the domain, whoever asks.
- **AC-31.3** A user who is `Owner` in A and `Member` in B has `Owner` rights in A only.

### Authorization
- **AC-31.4** Given a member without the permission an endpoint needs, then `403` with reason `permission_denied`, no handler runs and nothing changes. Given the permission, it works as before.
- **AC-31.5** Every admin endpoint names its permission. A test lists all admin routes and fails for one that names none; the dashboard needs membership only, and `me` needs only a signed-in user.
- **AC-31.6** A test calls every admin route as `Member`, `Admin` and `Owner` and compares the result with the table above.
- **AC-31.7** Given a member whose role changes, then the next request follows the new role with the same access token.
- **AC-31.8** Checks run in this order: signed in (`401`), tenant access (`403`, slices 29 and 37), permission (`403`), record exists (`404`). A member without the permission cannot find out whether a record exists. Validation (`400`) runs after the permission check.
- **AC-31.9** The global `Admin` role no longer gives access to anything.
- **AC-31.21** (added 2026-12-17) Given a page that was open when the member's role changed, when an action answers `permission_denied`, then the page says "You do not have permission to do this." and the menu and buttons follow the new role without a new sign-in.

### Dashboard
- **AC-31.10** The dashboard shows only the tasks, counts and activity of areas the member can read.

### Sensitive details
Moved to slice 40 (human, 2026-12-17, Gate 1b): AC-31.11 to 31.14, 31.18 to 31.20 and 31.22 to 31.24. Until then downloading any file needs `sensitive_data.read`.

### Screens
- **AC-31.15** Menu items, pages and buttons a member has no permission for are not shown. Opening such a page by URL shows "You do not have access to this page."
- **AC-31.16** `GET /api/admin/me` returns, for each of the user's companies, their role and permissions there (reworded at Gate 1b, human, 2026-12-17).
- **AC-31.25** (added 2026-12-17) The past-due banner is shown to owners only (replaces "every member" in AC-37.11).
- **AC-31.17** Browser: an `Owner` completes the existing admin journeys. The read-only `Member` view is covered by component and integration tests.

## Questions answered at Gate 1a (human, 2026-12-17: yes to all)
1. Is the permission table right: one `manage` permission per area, and approving a candidate needs all three permissions for details? Default: yes.
2. `Member` sees names, emails, phone numbers and emergency contacts, but no pay rates, tax code or KiwiSaver? Default: yes. Slice 28 treats these three as openly visible (AC-28.1); this replaces that for members without the permission.
3. Is "visa expired" withheld like the date itself, including its dashboard task (AC-31.22)? Default: yes.
4. Is a candidate's personal link shown only to members who may see everything behind it (AC-31.23)? Default: yes.
5. Is the past-due banner limited to owners (AC-31.25)? Default: yes.
