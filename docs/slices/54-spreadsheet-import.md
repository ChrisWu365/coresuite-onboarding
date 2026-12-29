# Slice 54: Spreadsheet import

## Goal
A new company brings its existing workers in from a spreadsheet (PRD §17).

## Scope
- A template to download, an upload, a preview with the errors per row, then the import.
- Import of current employees and the site each one works at; nothing is saved until the preview is confirmed.
- Clear rules for people who already exist.
- An employee no longer needs a candidate record: an imported one has none.
- A dashboard task for active workers who were never assigned a mandatory H&S document, because the import can create many of them.

## Out of scope
- Import of signed contracts and other files; repeated synchronisation; imports from other products.
- Updating existing employees from a file; former employees and rehires; people who have not started yet (they are invited as candidates).
- Right to work and visa dates: moved to [slice 56](56-expiry-warnings.md), because the app cannot correct them after they are saved. Tax, KiwiSaver, bank and pay details: the payroll product holds them, and they cannot be corrected here either.
- More than one site per person in the file (the others are added on the employee page); undoing an import in one step.

## Domain invariants
- An employee comes from exactly one of two places: the activation of a candidate, or an import. Only the import creates one without a candidate, and only for someone who has already started work.
- One candidate still has at most one employee.
- An import never says that an agreement was signed or an H&S document was acknowledged.
- Everything in one import is saved, or nothing is.
- An import never changes a person or a site that is already in CoreSuite.

## Legal and privacy basis (not checked by a lawyer)
Looked up on 2026-12-29:
- The employer keeps a signed copy of each employment agreement and gives the employee a copy on request ([employment.govt.nz, Record keeping](https://www.employment.govt.nz/starting-employment/rights-and-responsibilities/record-keeping), read in search excerpts). The import holds no agreement, so the result page says that the company's own copies must be kept.
- Collect only what is needed (Privacy Act 2020, principle 1; general knowledge). So the file is read and discarded, columns the import does not know are never stored, and IRD and bank numbers are not among the columns.
- Since 1 May 2026 an organisation that collects personal information about someone from another source must tell them, with exceptions ([privacy.org.nz, principle 3A](https://www.privacy.org.nz/privacy-principles/3a/), read in search excerpts). Our reading is that a company moving records it already holds is not a new collection. The lawyer checks this.

## Acceptance Criteria

Status: **CONFIRMED (gate policy, 2026-12-29)**: decided by the agent in autonomous mode, not approved by the human.

### Opening the import and the template
- **AC-54.1** Given a member with `employees.manage`, `sites.manage`, `sensitive_data.read` and `pay.read` (today `Owner` and `Admin`), then the employee list offers "Import employees", also when the list is empty. Without all four the button is absent, the page is refused and every import request is `403` `permission_denied` before the file is read. Not signed in is `401`.
- **AC-54.2** The template is an Excel file (`.xlsx`). Its first sheet has only the headings; its second sheet explains each column with an example. Columns: Full name, Email, Position and Start date (required); Phone, Date of birth, Address, Emergency contact name, Emergency contact phone, Emergency contact relationship, Site and Site start date (optional). Phone columns are text, so a leading 0 is kept.
- **AC-54.3** The page says before the upload that the import is for people who already work for the company, that new hires are invited as candidates, and that the file itself is not kept.

### Reading the file
- **AC-54.4** Only the first visible sheet is read, with the headings in row 1, in any order, ignoring upper and lower case and extra spaces. Empty rows are skipped. A column with an unknown heading is not imported, and the preview names it. Extra spaces and line breaks inside a value become one space.
- **AC-54.5** These are refused as a whole with `400` under `file` and a message that says what to do: no file, an empty file, not an `.xlsx`, a password-protected or damaged file (also one built to overload the server: nesting, tags or texts far beyond any real spreadsheet), a file with macros, larger than 2 MB, unpacked larger than 20 MB, a missing required heading (all missing ones are named), the same known heading twice, content beyond column 100, no rows, more than 500 rows.
- **AC-54.6** Dates are accepted as Excel dates and as text in the forms `2026-03-09` and `9/3/2026` (day first). A formula counts with the value Excel saved. The preview writes dates with the month as a word, so that a swapped day and month is visible.

### Checking the rows
- **AC-54.7** Each row is checked by the rules of the employee form (lengths, email format, date of birth). A row has an error when: a required value is missing; a value breaks one of those rules; a cell holds an Excel error; the start date is after today in New Zealand ("has not started yet: invite them as a candidate") or before 1950; a site start date has no site, is before the start date or is after today.
- **AC-54.8** Every error of a row is listed, with the spreadsheet's row number and the column. Messages about a date of birth, an address, a phone number or an emergency contact never repeat the value.
- **AC-54.9** Given a phone number that Excel stored as a number, then the row has a warning that a leading 0 may be missing. A warning does not stop the import.

### People who already exist
Emails are compared ignoring case and surrounding spaces, within the company only. The first rule that fits a row decides, in this order: missing or invalid email (error), current employee (AC-54.10), open candidate (AC-54.12), former employee (AC-54.11), the same email twice in the file (AC-54.13).
- **AC-54.10** The email of a current employee (onboarding, active or offboarding): the row is skipped as "Already in CoreSuite", with a link to the employee. Nothing about the person changes, whatever the row says. The same holds for an earlier address of someone who left, came back and is employed now under another address: the link opens the current record.
- **AC-54.11** The email of a former employee, without a current employee or an open candidate, and nobody employed who continues that record: the row is skipped as "Former employee", with a link and the advice to invite the person as a candidate if they come back.
- **AC-54.12** The email of a candidate who is not closed and not activated: the row has an error that says the person is being onboarded (also when they worked here before), and to activate or close the candidate, or remove the row. A closed candidate does not matter.
- **AC-54.13** The same email in two or more rows that would otherwise be imported: every one of those rows has an error that names the other row numbers (at most ten, then how many more).
- **AC-54.14** The name of a current employee, or of another row, with a different email: a warning that this may be the same person.
- **AC-54.15** A skipped row is not checked further, so an old file with new rows added can be uploaded again.

### Sites
- **AC-54.16** A site name is matched with the company's sites, ignoring case and extra spaces, also spaces inside a stored name. A name that fits several sites this way takes the one written the same except for case; without one it is an error. A name that does not exist yet is created by the import, once, without an address; the preview lists each new site with its number of people before anything is saved. The name of a deactivated site is an error.
- **AC-54.17** The assignment starts on the site start date; without one, on the day of the import, and the page says so. An employee without a site is imported without an assignment.

### Preview and import
- **AC-54.18** The preview shows how many people will be imported, are skipped and need fixing, the rows with name, email, position, start date and site, and filters for these groups. It does not show dates of birth, addresses, phone numbers or emergency contacts; it says how many of the people to import have a value in each of these columns.
- **AC-54.19** The preview saves nothing. Neither the file nor its content is stored or logged, by the preview or by the import.
- **AC-54.20** While a row has an error, or when no row is left to import, the import is not offered, and the API refuses it with `400` under `file`, even with the current fingerprint; with an outdated one the answer is `409` (AC-54.22). HR corrects the spreadsheet and uploads it again.
- **AC-54.21** Given a preview without errors, when HR confirms, then all people to be imported are saved together with their new sites and assignments, and the page shows how many were imported and skipped and which sites were created.
- **AC-54.22** Given something the preview showed has changed meanwhile (another member added a person, invited a candidate, deactivated a site or already imported the file; the day changed; another readable file is sent), then nothing is saved, the answer is `409` under `status`, and the page checks the same file again and says that the result has changed. So sending the import twice never creates a person twice.
- **AC-54.23** Two imports of one company run one after the other. An import and an activation, a new candidate or an email change with the same email at the same moment end with one person holding the email and no unexpected error. If the wait for the other request is too long, the answer is the usual `503` (`database_busy`, or `server_busy` when too many files are being read at the same time): nothing was saved, and the page offers to try again with the same file.
- **AC-54.24** Leaving the page with a chosen file that was not imported asks first (AC-48.14, AC-48.18). Leaving while the import runs asks "The import is still running": it is saved as a whole or not at all, and who leaves does not see the result here; "Stay on this page" (focused) or "Leave". Reloading or closing the tab gets the browser's own question. If the connection is lost during the import, the page says that the result is unknown and offers to check the file again.

### The imported employee
- **AC-54.25** An imported employee is `Active`, and nobody is emailed. The history says "Imported from a spreadsheet" with the member and the time, and names the site assignment. The history entry records that no agreement or H&S acknowledgement was on file; it holds no personal data.
- **AC-54.26** The employee page says "Imported from a spreadsheet" where others link to the candidate record. Payroll and right to work show that nothing was recorded.
- **AC-54.27** No H&S document is assigned by the import. The result page says so and leads to the H&S documents, where HR can assign them to everyone (which sends the link emails). It also says that no agreement is recorded, that the company keeps its signed copies, and that no visa dates are recorded, so CoreSuite does not warn about them.
- **AC-54.28** From then on an imported employee works like any other: editing, sites, contracts, H&S documents and links, offboarding, and coming back later as a candidate (AC-26 rules).
- **AC-54.29** Given an owner opens "Who viewed sensitive details" of an imported employee, then it shows the entries of this employee only, and works when there are none.
- **AC-54.30** Date of birth, address, phone, email and emergency contact are encrypted like those of other employees. No import request sees or uses the people, candidates or sites of another company.

### Workers missing a mandatory H&S document
- **AC-54.33** Given active employees who were never assigned at least one of the active mandatory H&S documents (no row of any version, whatever its status), then a member with `hs.read` sees the pending (not overdue) dashboard task "Workers missing a mandatory H&S document" with their number, after "H&S acknowledgements outstanding"; it counts people, and "waiting since" is the day the employee was created in CoreSuite. It opens the person, or the employee list with exactly these people (AC-47.4, AC-47.5). Without `hs.read` the task is absent and the list filter is `403`. Optional and deactivated documents do not count. This covers every active employee, not only imported ones, for example after a document became mandatory.

### The set-up card
- **AC-54.34** Step 4 ("Invite your first candidate") is also done when the company has an employee, so that a company which starts with an import can finish the card. For a member without `employees.read` only candidates count, so the card reveals nothing new (AC-48.21). The card does not mention the import; the employee list does.

### Size and browser
- **AC-54.31** With 500 rows and 2,000 people already on record, the preview and the import each answer within 5 seconds (integration test host, after a warm-up), and the number of read statements does not grow with the number of rows.
- **AC-54.32** Browser: HR downloads the template, uploads a file with one error, sees the row and column, uploads the corrected file, imports it and finds an imported employee with their site.

### Changes to earlier rules
- **PRD §2.2 and §3.1**: an employee is created by activating a candidate **or by an import**. An import is the explicit admin action, never automatic.
- `hr-domain.md` ("Activation … is the only path to an employee") and **domain rule 1(a)-(b)** (signed contract and acknowledged H&S before `Active`): the import is the recorded admin override for people who already work there.
- **AC-17.12** stays true: activation is still the only path from a candidate to an employee.
- **AC-48.1**: step 4 is also done with an employee (AC-54.34). **AC-23.4, AC-47.5, AC-47.10**: one more task and one more filter behind `hs.read` (AC-54.33). **AC-48.14**: an own question while the import runs (AC-54.24).
- **AC-41.16**: the entries of the candidate record are added only when there is one.
- **Employee API**: `candidateId` can be empty.

## Gate decisions

Gates 1a and 1b were reviewed together in two rounds by a `gate-reviewer` (2026-12-29). Autonomous mode: the agent decided the `HUMAN` items too; none of this is the human's approval, and the human can reverse any of it.

- Round 1, decisions 1 to 16: `AGREE` for 6, 7, 8 and 16; `HUMAN` for the others, each with agreement to the choice. Its 11 findings were all accepted: the order of outcomes, the visible H&S gap, the visa note, `503`, leaving while the import runs, spaces in site names, reader edges, the bulk-write rule, the set-up card, a wrong quote and the rollback note.
- Round 2, decisions 17 to 20: `HUMAN` for 17 and 18, `AGREE` for 20, `DISAGREE` for 19 (first choice: no question). Accepted, as were its corrections to AC-54.20, 54.27, 54.33 and 54.34. There is no third round, so the final wording of decisions 17 to 19 was not reviewed again.

| No. | Decision | Options | Established practice | Choice | Kind |
|---|---|---|---|---|---|
| 1 | Employee without a candidate | (a) `candidate_id` becomes nullable; (b) create an artificial candidate per person; (c) a new "person" table | Do not store records of things that did not happen | (a): (b) would invent an onboarding with statuses, links and history; (c) is a redesign nobody asked for. The unique index and the foreign key stay and ignore empty values | root-cause fix |
| 2 | Status after the import | (a) `Active` through an own trigger `Import`; (b) `OnboardingInProgress` | Rules of a transition live in the machine | (a): they already work there, and nothing in the app can activate an employee without a candidate | root-cause fix |
| 3 | Who may be imported | (a) only people who have started; (b) anyone | The normal way stays the only way for new hires | (a): otherwise the import bypasses agreement and induction | root-cause fix |
| 4 | Existing people | (a) skip; (b) update; (c) refuse the file | Create-only import with skip of known emails | (a): (b) overwrites newer data with an old file, (c) makes a second upload impossible. Order when several rules fit: current employee, open candidate, former employee, twice in the file. An open candidate is an error, because importing would leave two records of one person | root-cause fix |
| 5 | Former employees | (a) skip with advice; (b) import as a rehire | A return needs a new agreement (slice 26) | (a): an old file would silently bring back everyone who left | root-cause fix |
| 6 | Rows with errors | (a) all or nothing; (b) import the good rows | One transaction | (a): the result is always the previewed one | root-cause fix |
| 7 | Between preview and import | (a) send the file again with a fingerprint of the preview; (b) keep the file on the server | Stateless; collect and keep as little as possible | (a): no personal data at rest, nothing to clean up, and the fingerprint proves that what was confirmed is what is saved | root-cause fix |
| 8 | File type | (a) `.xlsx` only; (b) also CSV | Excel, Google Sheets and LibreOffice all save `.xlsx` | (a): `.xlsx` keeps dates and leading zeros apart from text, CSV guesses separator, encoding and date order. Read with `DocumentFormat.OpenXml`, already in use; no new package | root-cause fix |
| 9 | Columns | (a) contact details, emergency contact, date of birth, site; (b) also right to work, IRD, tax, KiwiSaver, bank | Data minimisation; the right to correct (Privacy Act 2020, principles 1 and 7) | (a): what (b) adds cannot be corrected in the app after saving. Right to work moves to slice 56, which must be able to record a renewed visa anyway | root-cause fix |
| 10 | Unknown sites | (a) create them, shown before the import; (b) refuse | The preview shows every side effect | (a): a new company has no sites yet | root-cause fix |
| 11 | H&S documents | (a) assign none and lead HR there; (b) assign the mandatory ones and email everyone | No surprise emails to a whole workforce | (a) | root-cause fix |
| 12 | Permission | (a) the permissions for what the import does, together; (b) a new permission | Least privilege with existing permissions | (a): `employees.manage`, `sites.manage`, `sensitive_data.read`, and `pay.read` (decision 21) | root-cause fix |
| 13 | Preview and personal details | (a) do not return the values; (b) return them | Full values leave the server only through the log (slice 41) | (a) | root-cause fix |
| 14 | Screen | (a) an own page with three steps; (b) a sheet | A wide table needs a page | (a) | root-cause fix |
| 15 | Split | (a) one slice without right to work; (b) also split off the sites | Goal needs employees and sites together | (a): about 30 backend and 16 frontend production files; slices 46 to 48 had 71 to 92 | n/a |
| 16 | Recent activity on the dashboard | (a) unchanged; (b) leave out import rows | The feed shows the latest events | (a): an import is rare, and it is the latest event. Up to five rows are the last imported people; saved onboarding steps were left out (AC-23.14) because they come every day | n/a |
| 17 | People without H&S after the import | (a) a dashboard task with a list filter; (b) only the line on the result page | A gap in a legal duty stays visible until it is closed | (a), counted per mandatory document: the existing task counts only assigned documents, and a new version reaches only people who had the old one, so nobody would see the gap | root-cause fix |
| 18 | Set-up step 4 | (a) also done with an employee; (b) unchanged | A checklist can be finished | (a), for members who may read employees | root-cause fix |
| 19 | Leaving while the import runs | (a) an own question with "Stay" and "Leave"; (b) no question; (c) block the page | Do not lose the outcome of a save without a word (AC-48.16) | (a): with (b) a refused import goes unnoticed, (c) traps the member when the request hangs, and "Discard changes?" would be untrue | root-cause fix |
| 20 | Writing the rows | (a) through EF in one save; (b) set-based SQL (`01-backend-dotnet.md` §5, bulk writes) | Set-based for writes that cover the workforce | (a), an exception recorded in the rule file: encryption needs EF for the employees, the import is capped at 500 people, and AC-54.31 measures it | exception with a reason |
| 21 | `pay.read` for the import (added during the build, 2026-12-29, not reviewed by the `gate-reviewer`) | (a) require it; (b) leave it out | Whoever chooses the address that confidential mail goes to must be allowed to read that mail (AC-35.18, AC-46.35) | (a): the import chooses the email addresses that contracts are sent to later. Without it, a custom role (slice 35) that may not see pay could import a person under an address of its own and receive the contract another member sends. `Owner` and `Admin` have the permission, so nothing changes for them | root-cause fix |
