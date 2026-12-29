# Slice 51: Customer data export

## Goal
A company can take all its data and files with it, in a form that people and other systems can read (PRD §17, launch checklist in §14).

The deletion of a company that has left was split off on 2026-12-30: [slice 60](60-customer-data-deletion.md).

## Scope
- An owner downloads one ZIP file with all data and all files of the own company, after confirming it with a new code from the authenticator app.
- Every export is recorded, visible to the owners, and announced to them by email.
- What must be kept by law, by whom and for how long: [data-retention.md](../rules/reference/data-retention.md). The human delegated this answer to the agent (2026-12-29); it is *not checked by a lawyer*.

## Out of scope
Deleting a company (slice 60); export of a single person; scheduled exports; importing an export; the operator's own records about the company; encrypting the notes HR types ([slice 63](63-encrypted-notes.md)).

## Domain invariants
- The export holds nothing of another company, no password, no key, no link token and no fingerprint or hash of one.
- Everything the company has in CoreSuite is either in the export or named in its description as left out, with the reason. A new table, column or kind of file breaks a test until somebody decides.
- The server never stores an export and never holds one in memory.
- Data leaves only after the export is recorded.

## Acceptance Criteria

Status: **CONFIRMED (gate policy, 2026-12-30)**: decided by the agent in autonomous mode, not approved by the human.

### Who and how
- **AC-51.1** Given a member with the new permission `company_data.export`, then the menu has "Export data". The system role Owner holds it; Admin and Member do not. A custom role can get it only together with personal details, health answers, pay rates and the log of who viewed them, and it includes reading every area. Without it the page is refused and the API answers `403`.
- **AC-51.2** Given such a member asks for an export, then they type the current 6-digit code of their authenticator app. Without a right code nothing starts (`400` under `code`). A code counts once, also the one used to sign in. Wrong codes count towards the lock of the account (5, then 5 minutes); while it is locked the answer is `409`, also for a right code. Recovery codes do not count here.
- **AC-51.3** Given the code is right, then the browser downloads the ZIP by itself. The right to download belongs to this browser and this one export, holds for 5 minutes, works once, and is never part of an address. A second use, a late one, one for another export or one without it is refused and changes nothing. It also ends when the person's password or two-factor sign-in changes.
- **AC-51.4** Membership, permission and the company's access are checked again when the download starts (`403`), and at least every 30 seconds while it runs: a member removed, or a company suspended, meanwhile gets no more data and the entry says "Stopped".

### What is in it
- **AC-51.5** The ZIP holds every table of the company twice: `data/json/<table>.json` with exact values and `data/csv/<table>.csv` for spreadsheets (UTF-8 with a byte order mark, so that macrons show in Excel), with the same rows and columns. Encrypted details are readable in both. Dates are ISO 8601, times are UTC.
- **AC-51.6** It holds every file: `files/…`, sorted into a folder per person, named by kind and original name. `documents` gives the path of each file, so that another system can connect them. No file name can lead outside the folder or be refused by Windows, and no two are equal.
- **AC-51.7** It holds the company, its members (address, role, since), roles with permissions, invitations, the history of member and role changes, and a list that turns account ids into email addresses, former members included. What the platform administrator did as the operator (inviting an Owner, resetting a two-factor sign-in) is in the history without their name and without their note. Resending and revoking such an invitation can be done by members too: there the name is left out only when the person never was a member of this company. It holds no password, two-factor secret, token, token hash, email fingerprint or storage path, and nothing of another company, also when a person works for both.
- **AC-51.8** `README.txt` says in plain English what each table is, what is left out and why, how the tables connect, that text in the CSV files may start with an apostrophe (AC-51.10), that the list of exports shows this one as not finished, because the data is from its start, and that the company must keep the records itself, with the periods. `manifest.json` lists every data file with its columns and number of rows, and every file with size and SHA-256.
- **AC-51.9** A later slice that adds a table, a column, a document type or a kind of history entry of members fails a test until the export includes it or leaves it out with a reason. The test compares with the database itself, not only with the code.
- **AC-51.10** Given a text from a person starts with `=`, `+`, `-`, `@` (or their full-width forms), a tab or a line break, also after blanks, then its CSV cell starts with an apostrophe, so that no spreadsheet runs it as a formula. The JSON holds the exact text.
- **AC-51.11** All data tables of HR show one moment: a change made during the export is either in all of them or in none. Members and roles are read right after it.
- **AC-51.12** Given a file cannot be read, or was replaced while the export ran, then the export goes on; the manifest names the file and the reason, and the page says how many are missing.

### Log
- **AC-51.13** The page lists the exports of the company, newest first: when, who, result, number of files, files missing and size. Nobody can change or delete an entry in the application, and its database role has no right to delete one. The export holds this list too.
- **AC-51.14** When the download starts, and before the first byte, every candidate and employee gets an entry in the log of who viewed sensitive details ("Company data export"). When the entries cannot be saved, nothing is sent and the entry of the export says "Failed". Waiting for a person's record that someone is changing never holds up other people for more than about 2 seconds at a time.
- **AC-51.15** When the download starts and access was checked again (AC-51.4), every Owner of the company, the one who asked included, is sent an email that names the person and the time. It holds no link and no data. A failed or lost email does not stop the export, so the page promises only that we send one.

### When something goes wrong
- **AC-51.16** Given the download is cancelled or the connection is lost, then the server stops, frees the place and records "Stopped": within seconds when the connection is closed, within about 2 minutes when it is only silent or paused. A part of a ZIP cannot be opened, so nobody takes it for a whole one. The browser reports a failed download, never a finished one.
- **AC-51.17** Given the server fails during the export, then the connection is cut off (never ended properly), and the entry says "Failed". Given it is restarted, the entry says "Failed" after the start. An entry that no running export stands behind never keeps the company from a new export.
- **AC-51.18** Given the code was right but the download never started, then the entry says "Not started" after the 5 minutes, or at once when a new export is asked for.
- **AC-51.19** The export writes nothing to the server's disk, so a full disk is no matter for it as long as the database can save the entry; if it cannot, the export does not start. Nothing is kept, so there is nothing to clean up.

### Load
- **AC-51.20** At most two exports run at once on the server, one per company. The place is taken when the code is confirmed, so the page can say why not: `409` when the company's own export is running, `503` "The server is busy. Try again later." when both places are taken, without naming another company. A new request replaces an export of the company that was confirmed but not started. There is no limit on the total time, so that a large company gets its data over a slow line, but a download is ended when its reader takes less than 3 MB in a minute (50 KB per second).
- **AC-51.21** With 200 current and 1,800 former employees and 6,000 files: the data part is sent within 15 seconds on a developer machine, the number of database statements does not grow with the number of people, and the memory held by the server grows by less than 150 MB, also while two exports run.

### Page
- **AC-51.22** The page says before the start what the file contains (bank details, IRD numbers, health answers and pay in readable form), that it must be stored safely, and that the company must keep its records itself. While an export runs it shows that, and it updates by itself; other pages can be used meanwhile. It says that the download list of the browser shows the progress.
- **AC-51.23** "Completed" means that the server sent everything; the page asks the owner to open the ZIP once. Loading, empty, error, wrong code, locked account, running, stopped, failed and missing files each have their own text.

## Comparison with other products
Looked up on 2026-12-30 (search excerpts):
- **[Google Workspace](https://knowledge.workspace.google.com/admin/migrate/export-all-your-organizations-data)**: only super admins; all of them are emailed when it starts; the archive is made in the background and kept 60 days. We take the restriction and the email. We keep no archive: a copy of everybody's bank details that waits for 60 days is a risk, and our server has no room for it.
- **[Slack](https://slack.com/intl/en-gb/help/articles/201658943-Export-your-workspace-data)**: owners and admins; a ZIP of JSON files, prepared first, then an email says that it is ready. We send JSON too, and CSV for people without a developer.
- **[BambooHR](https://bamboohr.screenstepslive.com/m/53907/l/1891039-export-services)**: exports with employee documents are made by its staff, at a price outside a cancellation, for full admins, and expire after 28 days. Ours is self-service, at any time.

From general knowledge, not looked up: GitHub asks for the password or an authenticator code again before sensitive actions ("sudo mode"), and cloud storage hands out short-lived signed downloads. Nothing was found for Employment Hero.

## Gate decisions
Decided by the agent in autonomous mode, not by the human.

| # | Decision | Practice and reason |
|---|---|---|
| 1 | Split: 51 is the export, 60 the deletion, 63 the encryption of typed notes. | The deletion needs its own rights in the database, a waiting state and a rehearsal; together they cannot be reviewed in one sitting. |
| 2 | The company must keep its records, CoreSuite keeps nothing after it leaves; the periods are in `data-retention.md`. | Official sources, cautious where they are silent. *Legal, not checked by a lawyer.* |
| 3 | The ZIP is made while it is downloaded and never stored. | A stored archive needs disk, encryption, expiry and cleaning, and is the most valuable file on the server. *Root-cause fix.* Price: a broken download starts again from the beginning. |
| 4 | Native browser download with a one-time ticket in an HttpOnly, SameSite=Strict cookie, instead of the way other files are loaded (`fetch`, then a blob). | Measured on 2026-12-30: Chromium held a 1.5 GB `fetch` download in memory (private context). A ticket in the address would end up in logs and the browser's history. |
| 5 | A new authenticator code confirms it, without the password. | "Sudo mode". The browser of an unattended computer may know the password, but not the code. The app never sees passwords. |
| 6 | An ordinary permission, held by Owner; a custom role needs all three groups of details and the view log with it. | Code never decides by role name (`docs/rules/01`). The export then shows nobody more than the role allows. |
| 7 | JSON and CSV, both. | CSV cells must be changed against formulas, so CSV alone would not be exact; JSON alone is of no use to a small company. |
| 8 | Formula protection by an apostrophe. | OWASP "CSV Injection". Phone numbers with `+64` get it too; the JSON has them unchanged. |
| 9 | One row per person in the view log, instead of one row for the export. | The log promises to answer "who has seen this person's details?" (AC-41). |
| 10 | At most two at once, one per company; no limit on the time, but a minimum speed of 50 KB per second, measured by our own counter over one minute. Kestrel's response rate limit was the first idea; the second review pointed out that its grace period starts again with every write, so that a very slow reader would never be ended. | Changed after the review: a limit of 2 hours could make the export of a large company impossible, and a paused download would have held a place for as long. *Rest risk:* two slow but steady downloads block a third company until they end. |
| 11 | A suspended or expired company cannot export. | Unchanged rule of AC-37. *Workaround until slice 60*, which gives a leaving company its own state: the administrator keeps the company open until it has its export. |
| 12 | Notes of the platform administrator about the company (reasons for a suspension, for example) are left out, and the README says so. | They are the operator's records, not the company's. *Legal, not checked by a lawyer.* |
| 13 | `review_note` and typed `audit_logs.reason` will be encrypted, in slice 63. | Their neighbours are. It rewrites data, so it is not done on the way. |
| 14 | The emails go to every Owner by system role, not to everyone with the permission. | An Owner can act on it (remove the member); as for a replacement Owner (AC-34.18). |
| 15 | Access is checked again during the download, and the ticket holds the account's security stamp. | Added after the review: otherwise nobody could stop an export that runs for hours. |

Review (`gate-reviewer`, 2026-12-30): 3 to 5 and 7 to 9 agreed; 1, 2, 6 and 11 to 13 are `HUMAN` topics (scope, law, permissions, access, data) and were decided by the agent under §0; 10 was a disagreement and was changed. The review also found that a refused download would not reach the page, that one approval could block the export and the export could hold up the people in it, that access was checked only at the start, that a note of the platform administrator would have been in the export, and two wrong facts in the doc of slice 60. All are changed.

Second round (2026-12-30): 14 agreed, 15 is a `HUMAN` topic (access), 10 was a disagreement again. All eleven points were taken over: an own speed counter, a timer for the access check, more and shorter tries for the view log, the address of an administrator who is also a member, invitation events made by the platform, the order of a deletion in slice 60, and smaller ones. The policy has no third round, so these last changes were not reviewed again at the gate; the code audit checks them.
