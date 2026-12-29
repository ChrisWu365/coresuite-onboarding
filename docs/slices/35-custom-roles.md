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

Status: **CONFIRMED (gate policy, 2026-12-29)** (drafted 2026-12-16, completed and reviewed by `gate-reviewer` 2026-12-29; decided by the agent in autonomous mode, `docs/rules/06-gate-decisions.md` §0, not approved by the human).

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

### Added at Gate 1a (2026-12-29)
- **AC-35.16** (includes) A permission whose screens name people includes the `read` of those people: `contracts.read` and `emails.read` include `employees.read` and `candidates.read`, `hs.read` includes `employees.read`. `candidates.manage` includes `contract_templates.read`, because inviting picks a template. These are shown and applied like AC-35.4, also through a chain (`hs.manage` includes `hs.read`, which includes `employees.read`).
- **AC-35.17** (needs) `candidates.manage` needs `sensitive_data.read`, `health.read` and `pay.read` in the same role, because whoever invites chooses the address that gets a link opening all three. A role without them is refused under `permissions`; the page says so and does not tick them by itself.
- **AC-35.18** Given a member without `pay.read` or without `sensitive_data.read`, when they change an employee's email address, then `403` `permission_denied` and nothing changes: an unsent contract goes to that address, and opening that file needs both. A change of case alone, and every other field, still works. The form shows the address read only with the reason.
- **AC-35.19** A role that already holds a permission the caller lacks cannot be edited or deleted by that caller (`403`), also when the change only takes permissions away.
- **AC-35.20** Given an invitation whose role was deleted after it was accepted or revoked, then resending or revoking it is still `409`, not an error.
- **AC-35.22** Given a member whose role holds a permission the caller lacks, then the caller cannot change that member's role or remove them (`403`), and the row offers no action. Leaving stays open to everyone. For the three system roles this changes nothing.
- **AC-35.23** A role name with a line break, another control character or an invisible format character (zero-width space, text-direction override; joined emoji too) is refused under `name`, because the name goes into the invitation email and must not look like another role's.
- **AC-35.21** The history of an invitation and of a role change names the role, so it can be read after the role is deleted.

## Gate decisions
Decided by the agent under autonomous mode on 2026-12-29.

| # | Decision | Reason |
|---|---|---|
| 1 | `roles.manage` stays with the `Owner` only; an `Owner` can give it through a custom role | Least privilege; the default of the draft |
| 2 | `candidates.manage` needs the three permissions for details (AC-35.17). A recruiter without bank details, which slice 31 gave as an example, can therefore read candidates but not manage them. Supersedes, for roles that can be stored, AC-31.20 (inviting without `pay.read`) and the partial cases of AC-46.18, AC-46.19 and AC-46.35; their checks in the handlers stay as a second layer | Closes the open item of slice 46 at its source, for every path that sends a link. Root-cause fix. Opening it later means hiding entered details from a reopened link, which is a slice of its own |
| 3 | An employee's email needs `pay.read` and `sensitive_data.read` to change (AC-35.18) | Closes the open item of slice 40, also when another member sends the contract. Same rule as AC-46.35 for candidates |
| 4 | Area permissions that show people include the `read` of employees and candidates (AC-35.16) | Closes the open item of slice 31 in one place; the pages themselves name people, so hiding names on the dashboard only would not be enough. The number of people per site stays visible to `sites.read`: it is a count on the Sites page too and names nobody |
| 5 | Permissions are stored by their wire name in a `text[]` column on the role | Simplest form that meets AC-35.12; a role is always read whole |
| 6 | Deleting a role empties the role of its accepted and revoked invitations; the history keeps the name | A foreign key to a deleted role is impossible, and deleting the invitations would lose data |
| 7 | A member may only be changed or removed by someone who holds everything that member's role holds (AC-35.22) | Without it a custom role with only `members.manage` could demote an `Admin` or empty a role it may not edit |
| 8 | Included permissions are worked out when a role is saved, not when it is read | A role never gains access without somebody seeing it on the page; a later include rule needs its own data change |
| 9 | A file opens for whoever holds the permissions for its kind (`DocumentAccess`, slice 40), also without the `read` of candidates or employees | The page says that `sensitive_data.read` reveals personal documents, so the holder was given them; without the area no answer contains a file id. Raised by the audit, not a defect |

Reviewed by `gate-reviewer` (2026-12-29): 1 to 4 are topics the human would normally decide (permissions, privacy). Its five must-fix points were accepted and are in the criteria above.
