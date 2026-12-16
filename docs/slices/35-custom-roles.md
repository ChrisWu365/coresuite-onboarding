# Slice 35: Custom roles

## Goal
A tenant defines its own roles from the list of permissions, for example "Payroll" or "Site supervisor" (PRD §14).

## Scope
- List the available permissions; create, edit and delete custom roles; use them when inviting or changing a member.
- UI: a "Roles" page with permissions grouped by area.

## Out of scope
Changing system roles; several roles per member; permissions per site or record; roles shared between tenants; permissions defined by a tenant.

## Domain invariants
- System roles are never changed or deleted.
- A custom role contains only permissions from the list in code, and belongs to one tenant.
- Nobody can create, edit or assign a role with a permission they do not hold.
- A role in use, by an active member or a `Pending` invitation (expired or not), cannot be deleted.

## Acceptance Criteria

Status: **DRAFT** (2026-12-16; confirm at this slice's Gate 1a).

### Managing roles
- **AC-35.1** Given `roles.manage`, then the page lists system roles (read only, marked as such) and custom roles, each with its permissions and number of members.
- **AC-35.2** Given a name and at least one permission, when a role is created, then it can be chosen for invitations and members at once.
- **AC-35.3** An empty name, a name used in the tenant (ignoring case, system roles included), no permission, or an unknown permission is refused with the field named.
- **AC-35.4** Every `manage` permission of an area includes its `read` permission. The page shows included permissions as ticked, and the server applies them whatever was sent. `sensitive_data.read`, `health.read` and `pay.read` are never included silently; the page says what each one reveals.
- **AC-35.5** Given a permission the editor does not hold, then creating or editing a role that contains it is `403`.
- **AC-35.6** Given a role is edited, then its members have the new permissions from their next request.
- **AC-35.7** Two people editing one role at the same moment: the second gets `409` with the advice to reload.

### System roles and deletion
- **AC-35.8** Editing or deleting a system role is `409` with reason `system_role`, for an `Owner` too.
- **AC-35.9** Deleting a role with active members or pending invitations is `409` and gives both numbers. An unused role is deleted; accepted and revoked invitations and removed members do not block it, and the history keeps the role's name.
- **AC-35.10** A deletion racing an assignment or invitation with the same role ends with either the role in use or the role deleted, never a member without a role.

### Assigning
- **AC-35.11** Custom roles can be used everywhere system roles can in slice 33, with the same rules against giving more than one holds and for the last `Owner`.
- **AC-35.12** Given a permission in a stored role that no longer exists in the code, then it gives no access and causes no error.

### History and access
- **AC-35.13** Role created, changed (permissions added and removed) and deleted each write one `identity.audit_logs` row.
- **AC-35.14** Roles of another tenant are `404`. Without the permission `403`; not signed in `401`.
- **AC-35.15** Browser: the owner creates a role, edits its permissions, sees it offered in the invite dialog and deletes it.

## Open questions for Gate 1a
1. May only an `Owner` manage roles at first (`roles.manage` is not in the `Admin` role)? Default: yes; an `Owner` can create a custom role that has it.
