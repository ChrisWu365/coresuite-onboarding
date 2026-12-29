# Slice 60: Deleting a company that has left

## Goal
When a company leaves, its data is deleted for good after a waiting period, and a proof remains that holds no personal data (PRD §14 launch checklist, §17). Split from slice 51 on 2026-12-30.

## Scope
- The platform administrator starts the deletion of a company with a reason; a waiting period runs, in which it can be cancelled and the company's owners can still export (slice 51) but nobody can change anything.
- After it, database rows, files, queued emails and custom roles, memberships and invitations of the company are deleted, irreversibly.
- Sign-in accounts that no company needs any more are deleted with it.
- A restored backup cannot bring a deleted company back for good.
- A proof: what kinds of data, how many rows and files, when, by whom. No names, no addresses.

## Out of scope
Deleting a single person or record; deleting user accounts that also belong to another company; changing old backups; a company that starts its own deletion; deleting the first company of the installation (the start-up needs it).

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

## Domain invariants
- No row, file or account of another company changes, whatever goes wrong.
- A company is deleted only 90 days or more after somebody asked for it, and the database itself checks that.
- Its rows are deleted completely or not at all.
- What remains names nobody.

## Acceptance Criteria

Status: **CONFIRMED** (gate policy, 2026-12-30; reviewed by `gate-reviewer` in two rounds)

### Starting
- **AC-60.1** Given a platform administrator on the page of a company, then "Delete company" asks for a reason from a list (the company asked for it; the contract ended; the trial was not continued; made by mistake or for a test), the exact company name typed by hand and a new code of the authenticator app. The dialog shows the name, id, creation day and number of members. There is no free text, so that no personal data can get into the proof. Without the platform right the answer is `403`.
- **AC-60.2** A wrong name is `400` under `companyName` and uses up no code. A wrong or used code is `400` under `code`; wrong codes count towards the lock of the account, and a locked account is `409`, as in AC-51.2. An old version of the company is `409` `tenant_stale`. The first company of the installation is `409` and the page does not offer it.
- **AC-60.3** Every status (Trial, Active, PastDue, Suspended), also with a passed last day, can go to the new status `Leaving`, only through the state machine. A second request for a company that is leaving is `409`.

### The waiting period
- **AC-60.4** It lasts 90 days from the request. The company page and the list show "Leaving" and the day of the deletion, or that it is on hold (AC-60.22).
- **AC-60.5** From the next request on, nobody can read or change anything in the company: every request of a member is `403` `tenant_leaving`, portal links show the neutral page, queued emails wait, open invitations cannot be accepted. The one exception is AC-60.6.
- **AC-60.6** Whoever has the permission to export (Owners, and custom roles with it) still can, in the way of slice 51, also when the company was suspended or expired before. This is how such a company gets its data: the administrator starts the deletion. Other members see that the company is leaving, when, and that an Owner can export.
- **AC-60.7** The administrator can cancel until the deletion happens, without a code: it is the safe direction. The company goes back to exactly the status it had, with its last day unchanged. After the deletion a cancellation is `404`; while the deletion runs it waits and may ask to try again.
- **AC-60.8** While a company is leaving, the platform page refuses to rename it or to change its status, last day, reply address or Owner (`409`). Resetting a member's two-factor sign-in stays possible, because an Owner may need it to export.
- **AC-60.9** Every member gets an email when the deletion is asked for (with the day, the way to export, and whom to contact), when it is cancelled, 14 days before it, and when it is done. No email holds a link or data of the company. A failed email stops nothing, so the page says that we send them, not that they arrived.

### The deletion
- **AC-60.10** Within minutes after the 90 days the company is deleted by itself: every row of every HR table, its members, roles, invitations, its part of the member history, and the company itself. Afterwards no table holds its id, except the proof and, until AC-60.13 is done, the list of files.
- **AC-60.11** All rows go in one transaction. A crash, a restart or an error leaves the company complete and leaving; the next round tries again. Two rounds at once delete once.
- **AC-60.12** Nothing of another company changes: with two companies that hold rows in every table and share a person, every row and file of the other is the same before and after.
- **AC-60.13** Files are deleted after the rows are gone. A file that cannot be deleted stays on a list in the database and is tried again every few minutes, also after a restart; the page shows how many are left. A file that is missing already counts as deleted.
- **AC-60.14** An account is deleted with the company when it belonged to it (now or earlier), holds no platform right, and no other company has it as a member or in its history. Its sessions end. Every other account stays unchanged. A note that an account once got the platform right stays (it holds ids only): the start-up reads it, so that nobody gets that right twice.
- **AC-60.15** An export that runs at that moment is cut off within about 30 seconds, as for a suspended company. An email that is being sent is finished.
- **AC-60.16** A new table, a new column that names a stored file, or a new place that stores files fails a test until the deletion handles it.
- **AC-60.17** The database refuses to delete a company that is not due, whatever the application asks: the application can neither set nor change the time of a request, nor bring a cancelled or finished request back, nor delete a company, an account or a log entry in any other way. The first company is refused there too. (The ordinary rights on the rows of a company, for example to delete an invitation, stay as they are.)

### The proof
- **AC-60.18** "Deleted companies" lists for each: company id, reason, when asked, when deleted, the account id of the administrator, rows per kind of data, number of files and how many are left. No company name, no person, no address. Nobody can delete an entry in the application.
- **AC-60.19** The page says what the deletion does not reach: backups (encrypted, up to about 6 months), emails already sent, logs with ids (7 days, or until they are full), and files of an upload that broke off, which no record names.
- **AC-60.20** The proof is also written to a list outside the database, in a volume of its own that a restore does not replace, and is part of every backup. The administrator who asked gets it by email. The list is checked before a company is deleted; if it cannot be written then, nothing is deleted. If the disk fills up just after that check, the entry is written in a later round.

### After a restore
- **AC-60.21** Given a backup brings a company back that is on the list, then the application blocks it before it serves the first request and deletes it again within minutes, without emails to its people. This happens only after `deploy/restore.sh`; at any other start a listed company that exists is reported as an error and not touched, so that a wrong line cannot delete a living company. After a restore the application does not start with a list it cannot read. Entries of the proof that the backup does not have are filled in from the list.
- **AC-60.22** Given a backup holds a company that was leaving and is not on the list, then after the restore its request is on hold: the company stays closed (its Owners can export, and its pages name no day) and is never deleted by itself, because the request may have been cancelled after the backup was made. The page says so. The administrator cancels the request; if the company really leaves, they start a new one, with 90 new days.
- **AC-60.23** The runbook says how to restore on a new server with the newest list, and how to get back the data of a company that was deleted by mistake: in a separate folder, from a backup made before the deletion and without a newer list, so that it is not deleted again there.

### Load
- **AC-60.24** With 200 current and 1,800 former employees and 6,000 files, the transaction takes less than 60 seconds on a developer machine, requests of another company are answered as usual meanwhile, the number of statements does not grow with the number of people, and memory grows by less than 100 MB.

## Comparison with other products
Looked up on 2026-12-30 (search excerpts, pages not opened):
- **[GitHub](https://docs.github.com/en/organizations/managing-organization-settings/deleting-an-organization-account)**: type the name of the organisation; it cannot be restored. We take the typed name.
- **[Slack](https://slack.com/intl/en-gb/help/articles/204067366-Delete-a-workspace)**: only the primary owner, with the password; permanent at once; export first. We take the fresh check of the person, with a code instead of a password.
- **[OpenObserve](https://openobserve.ai/docs/user-guide/account-administration/identity-and-access-management/organization-deletion/)** (30 days) and **[TrueFoundry](https://www.truefoundry.com/docs/platform/tenant-deletion)** (7 days): a waiting period in which it can be cancelled. We take it, longer.

BambooHR's 30 days are in "Decided in slice 51". Nothing was found for Employment Hero. From general knowledge: a status "scheduled for deletion" with the date and a cancel button is common.

## Legal
*Not checked by a lawyer.*
- Not longer than there is a lawful purpose: [principle 9](https://www.privacy.org.nz/privacy-principles/9/) of the Privacy Act 2020 (S). That 90 days are still within the purpose is our reading.
- Backups: no New Zealand guidance was found. We follow the British [ICO](https://ico.org.uk/for-organisations/uk-gdpr-guidance-and-resources/individual-rights/individual-rights/right-to-erasure) (S): deleted in the live system, not used for anything else, replaced on a fixed schedule, and said openly.
- That the account id of the administrator and the id of the company may stay in the proof, and for how long (no end is set), is our reading.

## Gate decisions
Decided by the agent in autonomous mode, not by the human.

| # | Decision | Practice and reason |
|---|---|---|
| 1 | One slice, not two. | A company that can be scheduled but never deleted would look finished. |
| 2 | 90 days, a constant in the code and in the database function. | See "Decided in slice 51". |
| 3 | A new status `Leaving` that `Tenant.IsOpenOn` counts as closed; only the endpoints of the export carry a mark that lets it through. | Everything that asks the one rule closes by itself. *Root-cause fix.* A read-only company would need a decision for every endpoint. |
| 4 | A suspended or expired company gets its export by starting its deletion. | It is the only reason to open it; if it is not leaving, the administrator activates it. |
| 5 | The reason is chosen from a list. | Text typed by hand can hold a name; no check finds that. |
| 6 | Two database functions, owned by the owner, that delete one company and check themselves that it is due. | *Root-cause fix*: the right is as narrow as the task. A step at start-up would be a *workaround*: it needs a restart, holds up every company while it runs, and has the owner's rights over everything. |
| 7 | The time of the request comes from the database; the application may not write it. | Otherwise the check of the function would only repeat what the application says. |
| 8 | One transaction for all rows, files afterwards. | No half-deleted company, and no row that names a missing file. |
| 9 | Accounts no company needs any more are deleted. | Principle 9: no purpose is left. An account in the history of another company stays, because that company's export turns its id into an address. |
| 10 | Everything in the history of the company goes, the administrator's notes included; the proof replaces it. | The notes are typed and can name people. |
| 11 | The proof has the id of the company and not its name. | The name of a small company can be the name of a person. The emails name the id, so that somebody can ask later. |
| 12 | The list outside the database lies in a new Docker volume, in the backups and in the administrator's mailbox. | Free. The volume survives a restore on the same server, the other two the loss of the server. |
| 13 | A company on the list is deleted again automatically after a restore; one that was only leaving is put on hold until the administrator decides. | A cancelled request in an old backup would otherwise delete a customer who stayed. The review rejected "7 more days": a deletion must not depend on somebody reading a line in a terminal. The price is 90 new days in a rare case. |
| 14 | Members other than those who may export see no data in the waiting period. | The export holds everything; the smaller opening is the safer one. |
| 15 | The first company of the installation cannot be deleted. | The seeding and the platform administrator depend on it. The database functions refuse it too. |
| 16 | The proof is kept without an end date. | It names nobody, and a restore needs it as long as backups exist. |
