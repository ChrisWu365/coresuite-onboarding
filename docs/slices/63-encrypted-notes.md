# Slice 63: Encrypting the notes HR types

## Goal
What HR writes about a person is stored encrypted, as the person's other details are. Split from slice 51 on 2026-12-30, which answered the open question of slices 46 and 49.

## Why
`candidates.review_note` and `audit_logs.reason` are plain text in the database. HR types both when it asks a candidate for changes or closes one, and the text can name health, family or a visa. The neighbours `unmet_condition` and `offboarding_notes` are encrypted. Backups are encrypted, the database volume is not.

## Scope
- `candidates.review_note` becomes a `ProtectedField`.
- `audit_logs.reason`: only the free text people type is encrypted; fixed texts (site names, step names, ids) stay readable. (Checked: no list filters on them, only on the action.) Typed text goes to a second, encrypted column.
- Existing rows are encrypted at start-up, as the email fingerprints were filled (`EmailFingerprintBackfill`); the plain values are removed. This rewrites data and cannot be undone by going back to an older version.

## Out of scope
Site names and other data about no person.

## Acceptance Criteria

Status: **CONFIRMED** (gate policy, 2026-12-30; decided by the agent, not by the human).

### Storing and reading
- **AC-63.1** Given HR asks a candidate for changes or closes one (before or after signing), when the change is saved, then neither `candidates` nor `audit_logs` holds the typed text readable, and the same text does not appear in the log.
- **AC-63.2** The candidate page, the history, the candidate's own form, the email and the export show the same text as before, to the same people. The API contract does not change.
- **AC-63.3** Given a note of 1000 characters, also Chinese, Māori or emoji, then it is saved and read back unchanged. A longer one is refused as before.
- **AC-63.4** An encrypted note copied to another row or column is not accepted.
- **AC-63.5** The history text of an approval that states pay amounts is encrypted too. The page still shows "Pay rate changed." without amounts.
- **AC-63.6** Fixed texts of the history (site and step names, field names, ids, dates, versions) stay readable. No list, filter or search loses a function.
- **AC-63.7** Every audit action is sorted as fixed or personal. A new action fails a test until it is sorted, and an unknown one is encrypted. A set-based insert refuses a personal text.

### Existing rows at start-up
- **AC-63.8** Given rows from before this slice, when the api starts, then every note and every personal history text is encrypted, reads back exactly as before, and its plain value is gone. That includes `Rejected` and the typed override reasons of `EmployeeActivated`. Fixed texts are not touched.
- **AC-63.9** A second start changes nothing. After a stop in the middle, the next start finishes the rest, and no note is lost or encrypted twice.
- **AC-63.10** It runs per company: a row of one company is never changed under another.
- **AC-63.11** Given the key is missing or malformed, the api does not start. Given it is another key than the one that encrypted the company's data, the start stops before a note is changed and says so. The message holds no note.
- **AC-63.12** `updated_at`, `updated_by`, the version of employees and the history entries (number, actor, time, action) are the same as before.
- **AC-63.13** After the change the two tables' files on disk no longer hold the old texts, and neither do the planner's current statistics (`pg_stats`). If that clean-up fails or is interrupted, the api starts, logs a warning, and the next start tries again.
- **AC-63.14** Given older code wrote a plain note after the change, the next start encrypts it too, and it replaces an older encrypted one.
- **AC-63.15** With 2,000 people and 50,000 history rows the change takes less than 30 seconds on the developer machine. The measured time is written down.

### Gaps
- **GAP-63.1** Copies from before stay readable: encrypted backups (7 days on the server, up to about 6 months on the operator's computer), PostgreSQL's write-ahead log until its files are reused, freed disk blocks (also of the statistics) until they are overwritten, and emails already sent.
- **GAP-63.2** The key is on the same server as the database. Encryption protects a copied database or volume, not a server that somebody has taken over.
- **GAP-63.3** If older code runs on the changed data by mistake, it cannot clear an encrypted note. The note shows again under the newer version, also in the sentence of a closing. A plain note that older code writes and clears itself leaves dead rows without a clean-up. The code cannot tell these cases apart; `deploy/README.md` says to restore the backup instead.

## Measured (AC-63.15)
2,000 people, 50,000 history rows (5,000 personal), 1,500 notes, developer machine, test container, three runs on 2026-12-30: conversion 0.8 to 1.1 s, clean-up 0.3 to 0.5 s. A whole start with nothing left to do takes 0.6 to 0.7 s. The small server is slower; it was not measured there.

## Comparison
- **Looked up (search excerpts, 2026-12-30)**: BambooHR says that data is encrypted in transit and at rest, and sensitive fields too ([security](https://www.bamboohr.com/legal/security)). Employment Hero says that sensitive data is encrypted on disk ([help centre](https://help.employmenthero.com/hc/en-ca/articles/17426695780623-Employment-Hero-s-security-measures-and-single-sign-on-SSO)). Neither excerpt says whether notes are encrypted one by one.
- GitHub moved plain columns to encrypted ones by reading both forms while a background task converted the rows ([GitHub blog](https://github.blog/engineering/how-github-converts-previously-encrypted-and-unencrypted-columns-to-activerecord-encrypted-columns)). We convert before the first request instead: it takes seconds at our size, and the running application never has to accept a plain value.
- General knowledge: HR products usually let each note be private or shared. Not part of this slice; who sees a note does not change.

## Design (Gate 1b)
In [.ai/slices/63.md](../../.ai/slices/63.md). No screen changes, so there is no prototype.

## Gate decisions
Decided by the agent (autonomous mode). The human approved the start of the slice (2026-12-30) and none of these.

| No. | Decision | Options | Established practice | Choice | Kind |
|---|---|---|---|---|---|
| 1 | Where the encrypted value goes | (a) a second column; (b) the same column, and guess from the content which form a value has | Expand and contract | (a). With (b), a wrong key looks like plain text, and a note would be encrypted twice | root-cause fix |
| 2 | How old typed texts are found | (a) by action; (b) by content | Classify by origin | (a). An unclear action counts as personal | root-cause fix |
| 3 | When old rows change | (a) at start-up before the first request; (b) in the background | (b) for large tables | (a): small tables, and no code that reads two forms | root-cause fix |
| 4 | Pay amounts in approvals | (a) encrypt; (b) leave | Data minimisation | (a): one entry in a list, and the text is shown to nobody. `candidates.pay_rate` itself stays plain (proposal) | easy to change |
| 5 | `identity.audit_logs.note` | (a) leave out; (b) include | - | (a): not written by HR about workers, another module | proposal noted |
| 6 | Dead rows | (a) `VACUUM (FULL, ANALYZE)` once after the change; (b) wait for autovacuum; (c) a manual step | - | (a): (b) does not overwrite the text, (c) is forgotten. A marker in the database makes a missed clean-up run at the next start. It costs seconds and the space of a second copy of the two tables | root-cause fix |
| 7 | The old column `review_note` | (a) keep it, empty; (b) rename it; (c) drop it now | Contract only when nothing needs the old form | (a). With (b), older code would show ciphertext to the candidate. (c) would lose the notes of a restored old backup. | root-cause fix |
| 8 | Wrong key | (a) stop the start; (b) start with a warning | Fail closed | (a) | root-cause fix |
| 9 | Order of deploy | Backup before (the deploy makes one). An older version cannot run after it | - | Written in `deploy/README.md` | - |

The `gate-reviewer` agreed with 2, 3 and 8, and marked 4, 5, 7 and 9 as topics for the human while agreeing with the choices (decided by the agent). It disagreed with 1 and 6: a rename would let older code show ciphertext, the planner's statistics keep sample texts, an interrupted clean-up would never run, and it could wait too long for a backup. All four are accepted and built in.
