# Slice 31: Roles and permissions

## Goal
What a member may do depends on their role in the tenant, checked on the server for every endpoint. Sensitive personal details leave the server only for members allowed to see them (PRD §14).

## Scope
- Tenant roles in our own tables (ASP.NET Identity role names are global). Three system roles per tenant: `Owner`, `Admin`, `Member`.
- A permission list in code, and one authorization policy mechanism that replaces the single `Admin` policy on all admin controllers.
- Server-side withholding of sensitive details (the follow-up of slice 28).
- UI: pages, menu items and actions follow the member's permissions.

## Out of scope
Inviting members and changing their role (slice 33); custom roles (slice 35); several roles per member; rules per site or per record; a history entry each time details are revealed; platform administration (slice 34).

## Permissions

| Permission | Allows | Member | Admin | Owner |
|---|---|---|---|---|
| `candidates.read`, `employees.read`, `contracts.read`, `contract_templates.read`, `hs.read`, `sites.read`, `emails.read` | See the area | yes | yes | yes |
| `candidates.manage`, `employees.manage`, `contracts.manage`, `contract_templates.manage`, `hs.manage`, `sites.manage`, `emails.manage` | Every change in the area | no | yes | yes |
| `sensitive_data.read` | IRD number, bank account, date of birth, address, visa expiry, signer IP, and personal documents | no | yes | yes |
| `health.read` | Health answers and the topics to follow up | no | yes | yes |
| `pay.read` | Pay rates, wherever they appear | no | yes | yes |
| `members.read` | See members and invitations | no | yes | yes |
| `members.invite`, `members.manage` | Invite; change a role or remove | no | yes | yes |
| `roles.manage` | Custom roles (slice 35) | no | no | yes |

`emails` covers the outbox and the email templates. A `manage` permission includes the `read` permission of its area and nothing else, so a tenant can have a "Payroll" role without health answers, or a recruiter without bank details. Approving a candidate needs `candidates.manage` and all three of the permissions for details, because approving means checking them and confirming the pay rate.

## Domain invariants
- A member has exactly one role per tenant, and it belongs to the same tenant.
- `Owner` holds every permission, including ones added later. The permissions of system roles live in code, so a new permission needs no data change.
- System roles cannot be changed or deleted.
- Permissions are read on each request, never stored in the token.

## Acceptance Criteria

Status: **DRAFT** (2026-12-16; the role defaults are approved, the table and criteria wait for this slice's Gate 1a).

### Roles
- **AC-31.1** Every tenant has the three system roles; a new tenant gets them when it is created. Existing members of the default tenant become `Owner`, and nobody loses access they had.
- **AC-31.2** A change or delete of a system role is refused in the domain, whoever asks.
- **AC-31.3** A user who is `Owner` in A and `Member` in B has `Owner` rights in A only.

### Authorization
- **AC-31.4** Given a member without the permission an endpoint needs, then `403` with reason `permission_denied`, no handler runs and nothing changes. Given the permission, it works as before.
- **AC-31.5** Every admin endpoint names its permission. A test lists all admin routes and fails for one that names none; the dashboard needs membership only, and `me` needs only a signed-in user.
- **AC-31.6** A test calls every admin route as `Member`, `Admin` and `Owner` and compares the result with the table above.
- **AC-31.7** Given a member whose role changes, then the next request follows the new role with the same access token.
- **AC-31.8** Checks run in this order: signed in (`401`), tenant access (`403`, slices 29 and 37), permission (`403`), record exists (`404`). A member without the permission cannot find out whether a record exists.
- **AC-31.9** The global `Admin` role no longer gives access to anything.

### Dashboard
- **AC-31.10** The dashboard shows only the tasks, counts and activity of areas the member can read.

### Sensitive details
- **AC-31.11** Given a member without `sensitive_data.read`, `health.read` or `pay.read`, when they open a candidate or employee, then the response does not contain the values of that permission at all and says which group is withheld. Each permission works alone: with only `pay.read`, pay is shown and the rest is withheld. Tests check the response body, not the page.
- **AC-31.18** Withheld values do not appear elsewhere in a response either: history entries that state a pay rate ("Pay rate changed from ...") are shown without the amounts to a member without `pay.read`, and the health alert gives no topics to a member without `health.read`.
- **AC-31.12** Files of a candidate, employee or contract need `sensitive_data.read`. Employment agreements also need `pay.read`, because they state the pay rate. Otherwise `403`. Contract templates and H&S documents need only their own read permission.
- **AC-31.19** Given a member with `employees.manage` but not `sensitive_data.read`, when they edit an employee, then the form does not offer the withheld fields and saving keeps their stored values (the update replaces the whole record today, so a missing value would erase it). A request that sends a withheld field is `403`.
- **AC-31.20** Given a member without one of the three permissions, then approving a candidate is `403` and the page says what is missing. Without `pay.read` they can invite a candidate but not set a pay rate; that candidate then goes to review, as one without a pay rate does today.
- **AC-31.13** The page shows "You do not have access to these details" instead of the masked value and the Show button.
- **AC-31.14** With the permission the pages behave as in slice 28: masked until Show. Pay rates are shown without masking, as today.

### Screens
- **AC-31.15** Menu items, pages and buttons a member has no permission for are not shown. Opening such a page by URL shows "You do not have access to this page."
- **AC-31.16** `GET /api/admin/me` returns the role and permissions for the selected tenant, if one is named.
- **AC-31.17** Browser: an `Owner` completes the existing admin journeys. The read-only `Member` view is covered by component and integration tests.

## Open questions for Gate 1a
1. Is the permission table right, in particular one `manage` permission per area? Default: yes.
2. Should approving a candidate need all three permissions for details (IRD and bank, health, pay)? Default: yes.
3. May `Member` see names, emails and phone numbers, but not pay rates? Default: yes. Slice 28 treats pay as openly visible (AC-28.1); this replaces that for members without `pay.read`.
