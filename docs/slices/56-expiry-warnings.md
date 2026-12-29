# Slice 56: Expiry warnings

## Goal
HR acts before a visa expires, not after (PRD §17).

## Scope
- HR enters and corrects an employee's right to work and visa expiry date (moved from slice 54, 2026-12-29): until now both are copied once at activation and are read-only, so a renewed visa cannot be recorded, and imported employees have none.
- Dashboard tasks and list filters for visas that expire within 90 days, and for workers whose right to work is not recorded.
- The expiry date stays a sensitive detail (AC-41.7).

## Out of scope
A notification centre; email reminders (decision 2); tracking of licences and certificates; right-to-work columns in the spreadsheet import; editing tax, KiwiSaver and bank details; checking with Immigration New Zealand (VisaView); visa conditions such as employer or hours.

## Acceptance Criteria

Status: **CONFIRMED** (gate policy, 2026-12-29; decided by the agent in autonomous mode, not by the human).

"Current worker" below means an employee in `Active` or `OffboardingInProgress`. "Today" is the New Zealand day.

### Entering and correcting the right to work
- **AC-56.1** Given a member with `employees.manage` and `sensitive_data.read`, when they open an employee, then the group "Right to work" offers "Edit" (also when nothing is recorded, as for an imported employee), and the dialog asks for the status and, for a work or student visa only, the visa expiry date. Tax and bank details stay read-only and say so.
- **AC-56.2** Given valid values, when they save, then the page shows the new status and the masked expiry date, the dashboard and the list follow at once, and the answer holds no full expiry date (AC-41.1). It works in every lifecycle status, with or without a candidate, and never changes the candidate record. The page of an activated candidate no longer marks the visa as "Expired": from the activation on, the employee page is the one that tells.
- **AC-56.3** Status is required. A work or student visa needs an expiry date; the other statuses accept none, and changing to one of them removes the stored date. A missing status is a `400` under `workRightsStatus`, a problem with the date one under `visaExpiryDate`, each shown at the field, and nothing is saved.
- **AC-56.4** An expiry date in the past is accepted, because it is the truth HR has found out; the dialog says "This date has passed" and "The visa counts as expired." A date more than 10 years before or after today is refused as a typing error, because a wrong year would silence the warning. The candidate portal refuses a date more than 10 years ahead too, when the step is saved and when the details are submitted, because the date is copied from there.
- **AC-56.5** Given a visa expiry date is stored, when the dialog opens, then the full date is loaded and one entry "Right to work details · Edit right to work" is written to the view log (AC-41.4). While it loads, or when it cannot be loaded, nothing can be saved, and Retry is offered. Without a stored date nothing is loaded or logged.
- **AC-56.6** Without `employees.manage` or without `sensitive_data.read` "Edit" is not offered and the API answers `403` `permission_denied` before any lookup. An unknown employee, or one of another company, is `404`. When the permission is taken away while the dialog is open, the save is refused, nothing changes, and the dialog says "You do not have permission to do this." (AC-31.21).
- **AC-56.7** Each saved change writes one history entry "Right to work updated" with the member, the time and the names of the changed fields ("Status", "Visa expiry date"), never their values. Saving without a change writes nothing, whatever the stored date is.
- **AC-56.8** Both values stay encrypted in the database. No log line, email, URL, list, dashboard answer or history entry holds the expiry date.
- **AC-56.9** Two changes of one employee at the same moment, also one of the right to work and one of the profile, run one after the other: neither loses the other's fields. When the employee was changed after the dialog was opened (or after the page behind it was loaded), the save is refused with `409` under `version`: the dialog closes, the page shows the current state and says that nothing was saved. So nobody removes a date they never saw.
- **AC-56.21** The group "Tax and bank" reads "You do not have access to these details" for everyone without `sensitive_data.read`, whether something is recorded or not. For the others it reads "No payroll details were recorded for this employee." when all four values are empty, also after a right to work was entered.
- **AC-56.22** The view log accepts the purpose "Edit right to work" only for the right to work details (`400` under `purpose` otherwise), so an entry says what was really done.
- **AC-56.10** The dialog closes like every form with input: it asks before typed input is lost, and does not close while it saves.

### Warning before a visa expires
- **AC-56.11** Given current workers whose visa expires from today up to and including the 90th day from today, then a member with `employees.read` and `sensitive_data.read` sees the pending (not overdue) task "Visa expires within 90 days", first among the pending tasks, with their number and up to three names, soonest first, and no date. The list keeps its own order. The existing task is called "Visa expired" instead of "Work visa expired", because both cover student visas. It opens the person, or the employee list with exactly these people (AC-47.4, AC-47.5).
- **AC-56.12** A visa is in at most one of the two tasks: on its expiry date it still "expires soon", the day after it is "expired". The rule for "expired" stays `WorkRights.VisaExpiredOn`.
- **AC-56.13** The person leaves the task when a later date outside the 90 days, or a status without expiry, is saved, or when they become `Inactive`.
- **AC-56.14** On the employee's page the visa expiry date carries "Expires soon", next to the existing "Expired". Without `sensitive_data.read` the flag is withheld (`null`) like `visaExpired`.
- **AC-56.15** Without `sensitive_data.read` the task is absent and the list filter is `403` (AC-47.10).

### Workers without a recorded right to work
- **AC-56.16** Given current workers without a recorded right to work (imported people, and older records), then a member with `employees.read` sees the pending task "Right to work not recorded", after the other tasks, with their number and names; "waiting since" is the day the employee was created in CoreSuite. It opens the person or the list with exactly these people. It needs no further permission: the status is shown to every member who may open employees, and it is not in the withheld group.
- **AC-56.17** Once a status is saved, the person leaves the task. The employee page of a person without one says "Not recorded"; a member who may not enter it reads there which access is needed.
- **AC-56.18** The result page of an import no longer says that CoreSuite cannot warn about visas. It says that no right to work is recorded, that the dashboard lists these people until HR enters it, and that the visa warning needs the expiry date; for a member who may open it, it links to the list of AC-56.16.

### Size and browser
- **AC-56.19** The new filters answer within the target of AC-52.14, and one dashboard load reads the people with a visa date once, not once per task.
- **AC-56.20** Browser: HR opens an imported employee from the "Right to work not recorded" list, enters a work visa that expires within 90 days, finds the person under "Visa expires within 90 days", then records the renewed visa, and the person leaves that list.

### Changes to earlier rules
- **AC-17.15a**: the employee's right to work is no longer read-only. The payroll details are.
- **AC-23.4**: "no warning ahead of expiry" is replaced by AC-56.11. **AC-47.5, AC-47.10**: two more tasks and filters.
- **AC-54.26, AC-54.27**: the texts about right to work and visa dates (AC-56.17, AC-56.18).
- **AC-10.9**: the visa expiry date is at most 10 years ahead (AC-56.4). **AC-10.16**: "Expired" is not shown after the activation (AC-56.2). **AC-47.7** and others: the task name (AC-56.11).
- **AC-41.4**: one more form that shows a full value (AC-56.5).

## What was looked up (2026-12-29; not checked by a lawyer)
Read on the page, or in a search result that quotes it:
- Immigration New Zealand (INZ), [check if someone can legally work for you](https://www.immigration.govt.nz/work/for-employers/hiring-people-from-overseas/check-if-someone-can-legally-work-for-you/): the employer must check that a visa gives the right to work, and INZ suggests keeping a copy.
- INZ, [interim visas for employees](https://www.immigration.govt.nz/work/for-employers/hiring-people-from-overseas/interim-visas-for-employees/): an interim visa starts the day after the current visa expires, is not guaranteed, and ends when the application is decided, 21 days after a decline or withdrawal, or after 6 months. The employer can check it in VisaView.
- INZ, [post-accreditation checks](https://www.immigration.govt.nz/work/for-employers/getting-accreditation-or-approval-to-hire/employer-accreditation-for-the-aewv/meeting-your-aewv-accredited-employer-requirements/guide-to-post-accreditation-checks-for-aewv-employers/) (accredited employers): be able to show that you know the visa expiry dates, for example with HR records.
- Search result only, the pages were not opened: INZ advises applying at least 1 month before the visa expires, and most Accredited Employer Work Visas are decided within about 5.5 weeks. Employment New Zealand, [hiring temporary migrants](https://www.employment.govt.nz/starting-employment/hiring/hiring-temporary-migrants), says to keep good records of visa expiry dates, and that an employer must show reasonable precautions and due diligence.
- Not readable: the text of section 350 of the Immigration Act 2009. None of the official pages names a number of days for an employer's own reminder.

General knowledge, not looked up: a job check and gathering documents come before the application, which is why one month alone is late for an employer.

## Comparison with other products
Looked up through search results only, not tried out:
- Reminder tools for expiring documents commonly start 90 days ahead and repeat at 60, 30 and 7 days; an I-9 product uses 180, 90, 60 and 30 days; CheckWorkRights (Australia) starts at 30 days and repeats weekly; Zoho People and SAP SuccessFactors let the administrator choose.

General knowledge: BambooHR and Employment Hero remind by email or in a task list and keep the visa as a dated record on the employee.

| Pattern | Follow it? | Why |
|---|---|---|
| Warning about 90 days ahead | Yes | Leaves two months before INZ's "at least 1 month" |
| Steps at 60, 30 and 7 days | No | The task stays on the dashboard every day until it is solved, so a second reminder adds nothing there |
| Lead time set by the administrator | No | A sensible fixed value (AGENTS.md §3.1) |
| Email reminder | No, for now | Decision 2 |
| Correcting the visa on the employee's page | Yes | One place, with history |
| "Missing data" list | Yes | An unrecorded date can never warn |

## Gate decisions

Gates 1a and 1b were reviewed together by a `gate-reviewer` (2026-12-29). Round 1: `AGREE` for 11, `DISAGREE` for 6 and 9 (both accepted), `HUMAN` for the others, each with agreement to the choice. Its 14 further findings were all accepted. Round 2 on the changes: `AGREE` for 9, `HUMAN` with agreement for 6, 14 and 15; its remaining points (where the range is checked, when the version is taken, dates already stored in the portal, texts) were accepted. There is no third round. Autonomous mode: the agent decides the `HUMAN` items too; none of this is the human's approval, and the human can reverse any of it.

| No. | Decision | Options | Established practice | Choice | Kind |
|---|---|---|---|---|---|
| 1 | Lead time | (a) 90 days; (b) 30 or 60; (c) set per company | First reminder about 90 days ahead; INZ: apply at least 1 month before | (a), one constant on the server. One month is the applicant's last moment, not the employer's first | root-cause fix |
| 2 | Email reminder | (a) none; (b) a daily or weekly email to HR | Many products send one | (a): it would need a scheduler, a choice of recipients by permission and a wording without names, and the task is on the first page HR sees. Its own slice if a client asks | n/a (scope) |
| 3 | Who may change it | (a) `employees.manage` and `sensitive_data.read` together; (b) `employees.manage`; (c) a new permission | Who writes a hidden value must be allowed to read it (AC-31.19) | (a): the form shows the stored date, and the answer would otherwise tell a member that a date was there | root-cause fix |
| 4 | Where it is edited | (a) an own dialog on the "Right to work" group with an own endpoint; (b) more fields in "Edit profile" | One form per permission set | (a): "Edit profile" replaces the whole record and is open to members without `sensitive_data.read` | root-cause fix |
| 5 | Past dates | (a) accept, with a note; (b) refuse as in the portal | Records state what is true | (a): refusing would leave an expired visa unrecorded or invite a false date | root-cause fix |
| 6 | Wrong years | (a) refuse more than 10 years away; (b) no limit | Range check on dates (date of birth has one) | (a), in the one rule that the portal uses too, because activation copies the date from there (changed after round 1): 2062 instead of 2026 would silence the warning for good. Work and student visas run for a few years (general knowledge) | root-cause fix |
| 7 | History | (a) names of the changed fields; (b) old and new values; (c) only that it changed | The history holds no personal data, as `InvitationCorrected` | (a): the history is not encrypted and every member with `employees.read` sees it | root-cause fix |
| 8 | Missing right to work | (a) a dashboard task with a list filter; (b) only the import result page; (c) import columns | A gap stays visible until it is closed (AC-54.33) | (a), for everyone with `employees.read`, because the status is not withheld. (c) helps only later imports | root-cause fix |
| 9 | Two people edit at once | (a) row lock, later save wins; (b) row lock and version check with `409` | A version where a lost update matters (`01-backend-dotnet.md` §5) | (b), changed after round 1: the dialog starts from the loaded page, so with (a) a stale page could remove a date its user never saw, and the history holds no values to find it again | root-cause fix |
| 10 | Back to "not recorded" | (a) not offered; (b) offered | Correct a wrong entry with the right one | (a): the employer must know the right to work of every worker, and an emptied record would look like an old gap | n/a |
| 11 | View log | (a) an own purpose "Edit right to work"; (b) reuse "Edit profile" | The log says what was done | (a): fits the existing column, no migration | root-cause fix |
| 12 | Interim visa | (a) a hint in the dialog; (b) an own status | Record what HR can act on | (a): the date is not known in advance (INZ), so HR enters the latest possible day and is warned before it. It can end earlier (21 days after a decline), and the hint says so. An own status would also change the portal and the agreement data | n/a |
| 13 | Split | (a) one slice; (b) editing first, warnings second | One slice must be reviewable in one sitting | (a): about 13 backend and 14 frontend files, no change to stored data; the warning is useless without the editing | n/a |
| 14 | Old visa dates | (a) overwritten; (b) kept as dated records | Many HR products keep dated records (general knowledge) | (a): the question here is the current right to work, HR can keep a copy of each visa under Documents, and a history of visas is more personal data. A dated record can be added later, but overwritten dates do not come back | n/a (scope) |
| 15 | Task names | (a) "Visa expired" and "Visa expires within 90 days"; (b) keep "Work visa" | Labels are true for everyone listed | (a): student visas are listed too | root-cause fix |
