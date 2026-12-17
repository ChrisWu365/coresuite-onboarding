# Slice 40: Withholding sensitive details

## Goal
Sensitive personal details, health answers and pay rates leave the server only for members allowed to see them (PRD §14). Split from slice 31 at its Gate 1b (human, 2026-12-17); delivered right after it.

## Scope
- The server withholds the values of `sensitive_data.read`, `health.read` and `pay.read` in every response (the follow-up of slice 28). The permission table is in `31-roles-and-permissions.md`.
- File downloads by kind of file; the candidate's personal link; editing an employee and approving a candidate without full access.
- UI: withheld groups, as in `docs/design/prototype/RolesAccess.dc.html`.

## Out of scope
A history entry each time details are revealed; custom roles (slice 35).

## Approved design (Gate 1b of slice 31, human, 2026-12-17)
- Candidate and employee detail get a `withheld` list (`Personal`, `Health`, `Pay`); withheld values are null, and `visaExpired` becomes nullable. The candidate portal's own responses do not change.
- `submissionUrl` of create candidate and new link becomes nullable.
- `PUT /api/admin/employees/{id}` answers `403` `permission_denied` when a withheld field is sent, and keeps the stored value otherwise.
- The permission for a file depends on the file. For a caller without every file permission an unknown file also answers `403`, so nobody can test whether a file exists.
- Main safety test: a candidate and an employee filled with recognisable values; every read endpoint is called without each permission, and no value of it may appear in a response.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-17, Gate 1a of slice 31; the criteria keep their numbers).

### Dashboard
- **AC-31.22** (added 2026-12-17) The "visa expired" task needs `employees.read` and `sensitive_data.read`, because it states the expiry date and who it concerns.

### Sensitive details
- **AC-31.11** Given a member without `sensitive_data.read`, `health.read` or `pay.read`, when they open a candidate or employee, then the response does not contain the values of that permission at all and says which group is withheld. Each permission works alone: with only `pay.read`, pay is shown and the rest is withheld. Tests check the response body, not the page.
- **AC-31.18** Withheld values do not appear elsewhere in a response either: history entries that state a pay rate ("Pay rate changed from ...") are shown without the amounts to a member without `pay.read`, and the health alert gives no topics to a member without `health.read`.
- **AC-31.12** Files of a candidate, employee or contract need `sensitive_data.read`. Employment agreements also need `pay.read`, because they state the pay rate. Otherwise `403`. Contract templates and H&S documents need only their own read permission.
- **AC-31.19** Given a member with `employees.manage` but not `sensitive_data.read`, when they edit an employee, then the form does not offer the withheld fields and saving keeps their stored values (the update replaces the whole record today, so a missing value would erase it). A request that sends a withheld field is `403`.
- **AC-31.20** Given a member without one of the three permissions, then approving a candidate is `403` and the page says what is missing. Without `pay.read` they can invite a candidate but not set a pay rate; that candidate then goes to review, as one without a pay rate does today.
- **AC-31.26** (added 2026-12-18, human, after the audit) Given a member with `candidates.manage` but not `sensitive_data.read`, then activating a candidate is `403`, whatever the candidate's status, and nothing is written. The page does not offer the action and says what is missing. Reason: activation is refused for an expired visa, so its answer would reveal a withheld value.
- **AC-31.13** The page shows "You do not have access to these details" instead of the masked value and the Show button.
- **AC-31.14** With the permission the pages behave as in slice 28: masked until Show. Pay rates are shown without masking, as today.
- **AC-31.23** (added 2026-12-17) A candidate's personal link opens everything the candidate entered. Creating a candidate, making a new link and approving therefore return the link only to a member with `sensitive_data.read`, `health.read` and `pay.read`. For anyone else the email to the candidate is still sent, the response has no link, and the page says that the link went to the candidate by email, or that sending failed and a colleague with full access must make a new link.
- **AC-31.24** (added 2026-12-17) Names of uploaded files, emergency contacts, the right-to-work status and notes typed by HR (request for changes, rejection, offboarding) stay visible to everyone who can read the record.
