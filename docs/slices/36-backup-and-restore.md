# Slice 36: Backup and restore

## Goal
After a lost server, a failed migration or a mistake, the whole system can be brought back from a recent copy, and the way back has been tried (PRD §14). Delivered before slice 29, which changes every HR table.

## Scope
- An automatic daily backup on the production server: the database, the uploaded files and the `keys` volume (sign-in keys).
- A copy on the human's own computer, which fetches it. Backups are encrypted on the server before they are stored.
- A backup before every deploy that replaces a running version.
- A restore script with a runbook in `deploy/README.md`, and one rehearsal on another machine.
- A message when a backup fails.

## Out of scope
Cloud storage for the copies (human, 2026-12-16: own computer for now; to be reviewed at the launch checklist); continuous backup to a point in time; a standby server; backup or restore of a single tenant; metrics, logs and TLS certificates (they can be lost); backups of local and E2E stacks; a backup page in the application; general alerting (launch checklist, PRD §14).

## Domain invariants
- A backup is complete or it does not count: a partial one is never kept as the latest.
- `DATA_ENCRYPTION_KEY` and the key that opens the backups are never stored in or next to a backup. Personal fields and files stay encrypted inside it as well.
- Making a backup changes nothing in the running system.
- A restore never overwrites a database that holds data without an explicit confirmation.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-16, Gate 1a: own computer for the outside copy, up to one day of loss accepted, 14 daily and 6 monthly copies, failure email to `ADMIN_EMAIL`). AC-36.4, AC-36.5 and AC-36.14 were reworded for the own computer, and AC-36.18 and AC-36.19 added (confirmed at Gate 1b, 2026-12-16). AC-36.5 was reworded at Gate 2 (human, 2026-12-17): backups before deploys must not push out nightly ones.

### Making a backup
- **AC-36.1** Every night (New Zealand time) one backup holds the full database, all uploaded files and the `keys` volume, with its date and the deployed version.
- **AC-36.2** The application keeps running and answering during a backup. Files are copied so that every document recorded in the saved database has its file in the same backup, also when a document is uploaded or replaced meanwhile.
- **AC-36.3** Given any step fails, then the run is marked failed, its partial result is removed, and earlier backups are untouched.
- **AC-36.4** Every backup is encrypted on the server before it is stored, with a key whose other half is not on the server: the server can make backups but cannot open them. The human's computer fetches new ones by itself when it is on, checks that each arrived undamaged, and keeps a partial download apart from complete ones. Its access allows listing and fetching backups and nothing else on the server.
- **AC-36.5** The computer keeps the daily backups of 14 days and one per month for 6 months. The server keeps every backup of the last 7 days and never fewer than 7, so a computer that is off for up to a week misses none. Older ones are removed; the newest successful backup never is.
- **AC-36.6** Two backups never run at the same time; a second one waits or stops with a clear message.

### Before a deploy
- **AC-36.7** Given a server with a running stack, when a deploy starts, then a backup is made after the checks and before the new version starts. If it fails, the deploy stops and the old version keeps running.
- **AC-36.8** On a new, empty server the deploy skips the backup and says so.

### Restoring
- **AC-36.9** Given a backup, the encryption key and an empty server, when the runbook is followed, then the application starts, the administrator can sign in, a personal field and an uploaded file are readable, and an open candidate link works.
- **AC-36.10** Given a database that holds data, then the restore refuses to run unless the confirmation is given.
- **AC-36.11** Given a wrong encryption key or a damaged backup, then the restore says so before it changes anything.
- **AC-36.12** After a restore, a check compares the row count of every table with the numbers saved in the backup and confirms that every document has its file. It reports numbers and ids only.
- **AC-36.13** Restoring a backup of an older version works: the application applies the missing migrations when it starts.
- **AC-36.19** A restored copy for a rehearsal sends no email to real people: the restore refuses to run while email is switched on, unless it is told that this is the real recovery.

### Failure and privacy
- **AC-36.14** A failed backup sends an email without personal data to `ADMIN_EMAIL`. If email is switched off or fails as well, the backup is still marked failed on the server.
- **AC-36.18** Each side notices when the other stops: the computer shows a message when the server's newest backup is older than 36 hours or cannot be fetched, and the server sends the email of AC-36.14 when no backup has been fetched for 7 days.
- **AC-36.15** No secret, name or email address appears in a log, a file name or a command line of the backup.
- **AC-36.16** CI runs the whole cycle against a real stack: create data, back up, delete everything, restore, and check AC-36.9 and AC-36.12.

### Rehearsal
- **AC-36.17** The human restores a production backup on another machine once before slice 29 is deployed. The time it took and the result go into the retrospective, and the copy is deleted afterwards.

## Decisions at Gate 1a (human, 2026-12-16)
Own computer instead of a storage bucket, for now. Deleted data stays in backups for up to 6 months, which the privacy documents must say.

## Notes for Phase 1
- The server has little free memory (container limits 3.75 GB of 4 GB): prefer a scheduled job on the host over a new permanent container.
- A tool and any new secret need the human's approval at Gate 1b.
- Two copies, one on the server and one on a computer at one place, do not survive every accident. Review before the first outside customer.
