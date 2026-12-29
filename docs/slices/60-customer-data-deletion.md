# Slice 60: Deleting a company that has left

## Goal
When a company leaves, its data is deleted for good after a waiting period, and a proof remains that holds no personal data (PRD §14 launch checklist, §17). Split from slice 51 on 2026-12-30.

## Scope
- The platform administrator starts the deletion of a company with a reason; a waiting period runs, in which it can be cancelled and the company's owners can still export (slice 51) but nobody can change anything.
- After it, database rows, files, queued emails and custom roles, memberships and invitations of the company are deleted, irreversibly.
- A proof: what kinds of data, how many rows and files, when, by whom. No names, no addresses.

## Out of scope
Deleting a single person or record; deleting user accounts that also belong to another company; changing old backups.

## Decided in slice 51 (retention)
- The company must keep the records, not CoreSuite; CoreSuite keeps nothing after the waiting period ([data-retention.md](../rules/reference/data-retention.md)). *Legal: not checked by a lawyer.*
- Proposed waiting period: 90 days. BambooHR's terms name 30 days (search excerpt, 2026-12-30); 90 gives a small company time to notice and to check its export.

## Known facts (checked in the code on 2026-12-30)
- **No trigger** refuses a delete. These do:
  - the application's database role has no `DELETE` on `hr.sensitive_views`, `hr.data_exports` and `identity.audit_logs` (`DatabaseRoleSetup.GrantAsync`, taken away again at every start). So the deletion needs a database function owned by the owner role, limited to one company that is due, or a start-up step; the running application may not use the owner's connection;
  - foreign keys are `RESTRICT` and form circles, so no simple order works: template and H&S versions reference documents, documents reference candidates and employees, candidates reference template versions, and candidates and employees reference each other. So: empty the nullable references first, delete personal documents before the people, and company files after the versions. PostgreSQL never defers a `RESTRICT` key, so deferring would first need a migration of the keys. H&S documents also point at their current file;
  - row-level security is enabled, not forced. For the application's role a delete without `app.tenant_id` finds no rows and reports success; **for the owner, and so for a function it owns, there is no such protection: a forgotten tenant condition deletes the rows of every company.** Name the tenant in every statement, test with a second company, and count before and after;
  - `IdentityDbContext` refuses to delete a system role, and `Tenant` is documented as "never deleted".
- **Files** are found only through `hr.documents.storage_key`: read the keys before the rows go, delete the files after the commit, and keep a list for a retry after a crash.
- **Emails**: `hr.email_outbox` rows go with the company; account emails wait in memory only.
- **Logs**: Loki keeps 7 days, container logs are limited by size; both hold ids, not names.
- **Backups** hold the company until they are deleted: at least 7 days on the server (the last 7 are never deleted, however old), up to about 6 months on the operator's computer. They are encrypted. **A restore brings the company back**: the proofs must be kept outside the restored database and the deletion repeated after a restore.
- **Emails already sent**, some with signed agreements, stay at the email provider and with the people who got them. No deletion here reaches them; the proof must say so.
- The export catalogue (`Features/DataExport/`, slice 51) lists every table of a company, with a test that fails for a new one. Reuse it, so that the deletion cannot forget a table either.
- A suspended or expired company cannot export (`TenantAccessGuard`), so the waiting period needs its own state.
- Never run a deletion against the local stack; tests use containers only.

## Acceptance Criteria

Status: **DRAFT** (not written yet; they are drafted when the slice starts).
