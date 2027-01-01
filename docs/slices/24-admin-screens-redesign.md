# Slice 24: Compliance, email and sites redesign

## Goal
The remaining admin screens follow the design system: the compliance libraries show which version is active and what to do next, the email outbox makes failed emails obvious and easy to retry, the template editor is comfortable to write in, and sites show who works where (prototypes in `docs/design/prototype/`; PRD §11).

## Scope
- Contract templates: list (`ContractTemplates.dc.html`), detail with versions (`ContractTemplateDetail.dc.html`), preview dialog, upload sheet, sample download.
- H&S documents: list (`HsDocuments.dc.html`), detail with version history and quiz (`HsDocumentDetail.dc.html`), upload and publish-version as one sheet with the quiz editor (`HsUpload.dc.html`), the assign dialog with its result (`HsAssign.dc.html`), sample download.
- Email outbox (`EmailOutbox.dc.html`): status tabs, failed emails highlighted with their last error, retry and retry-all, the existing server-side pagination kept.
- Email templates: list (`EmailTemplates.dc.html`) and edit page with placeholder chips and preview (`EmailTemplateEdit.dc.html`).
- Sites: list (`Sites.dc.html`), detail with assignments (`SiteDetail.dc.html`), add / edit sheet, deactivate dialog.
- Built on the slice 21 components; every existing action and validation keeps its behaviour.

## Out of scope
API, schema or workflow changes; template wording; new email kinds; pagination for any other list.

## Acceptance Criteria

Status: **CONFIRMED** (human, Gate 1a, 2026-12-13, recommended defaults: readable outbox kinds, on-demand preview, failed alert on every tab, quiz card with answers, inactive items keep Reactivate / Activate).

Frontend only: no API, schema or permission change. Every existing action, validation, error message, loading / error / empty state and responsive behaviour is kept unless an AC below changes it. Prototypes: `docs/design/prototype/`.

**Contract templates**
- AC-24.1 Given templates exist, when the admin opens Contract templates, then a table shows Title (link to the detail), Latest version (`vN`), Published (date and time of the latest version) and Status (Active / Inactive badge), with "Upload template" as the page's primary action, and below the table a "Download sample template" link (changed after the human's bug list, 2027-01-01; wording decided by the agent: no explanatory copy). With no templates the empty state keeps its upload action and the sample download.
- AC-24.2 Given a template, when the admin opens its detail, then the header shows the title, its status badge, Deactivate / Reactivate (secondary) and, while active, "Upload new version" (primary); a "Version history" card shows "N versions" in its header and a row per version (version with a "Latest" tag on the newest, file name, published, published by, Download); the file field of the upload states the rules (`.docx` up to 10 MB with merge tags) (changed after the human's bug list, 2027-01-01; wording decided by the agent: no explanatory copy). An inactive template shows that it accepts no new version instead of the upload action.
- AC-24.3 Upload template / Upload new version is a sheet with the file field (dashed drop zone, chosen file row with Replace and Remove, error under the zone), keeping its preview (wide dialog, Close only) and sample download.

**H&S documents**
- AC-24.4 Given documents exist, when the admin opens H&S documents, then the table shows Title, Current version, Mandatory, Status, Pending and Acknowledged, the two counts right-aligned with tabular figures, a Pending count above 0 in the warning colour, and a "Download sample document" link below the table.
- AC-24.5 Given a document, when the admin opens its detail, then below the header (status badge; Deactivate / Reactivate, Assign, Publish new version as today) four tiles show Current version (`vN`), Mandatory, Pending (warning colour above 0) and Acknowledged; a Description card shows only when the document has a description; a "Quiz · version N" card shows the current version's questions with "N questions" in its header and the correct option marked by a tick, the success colour and the screen-reader text "(correct)", and is not shown when the current version has no quiz; the Version history card shows Version ("Latest" tag on the newest), File, Source (PDF / Word chip), Quiz ("N questions" or "No quiz"), Size, Published and Download.
- AC-24.6 Upload H&S document and Publish new version become one sheet (no longer a dialog) with a Document section (title, description (optional), mandatory checkbox, sample download; on publish only the file), the file field, and the quiz editor: each question a group "Question N" with its text, its options each with a "correct" radio, Add option / Remove option (Remove disabled at 2 options), Remove question, and "Add question" with "N of 5 questions". A mandatory document shows the quiz as required; an optional one has an "Add quiz" switch, off by default. Publish starts the quiz as a copy of the current version's quiz and says so. Quiz rules, limits and their messages are unchanged (`hs-quiz-rules.ts`). The sheet cannot close while saving.
- AC-24.7 Assign H&S document is a dialog with the choice "Selected employees" / "All eligible employees" (the list hidden for all), a "Select all listed" checkbox, "N of M selected", and the eligible employees with their position; after a successful assign the dialog becomes its result ("Assigned N", "M already assigned" when any were skipped) with Close as the only button. Assign stays disabled while nothing is selected in "Selected employees".

**Email outbox**
- AC-24.8 Given failed emails exist (the sidebar's `failedEmails` count > 0), when the admin opens the outbox on any tab, then a danger alert reads "N email(s) failed to send" with "Retry them one by one, or all at once from the header."; with none, no alert. The Failed tab shows the same count in the danger tone.
- AC-24.9 The table shows Kind (readable label: "H&S link", "Onboarding complete"), Recipient (link plus Employee / Candidate chip), Status (badge, and for a job with a last error that error below it in the danger colour; the separate Last error column goes), Attempts, Created, Next attempt (only while Pending), Sent and, for Failed rows, a Retry button. Retry all failed stays in the page header and its confirm dialog is unchanged.
- AC-24.10 Server-side pagination is kept: below the table "Showing X–Y of Z" with Previous / Next (disabled at the ends); the tab and page stay in the URL. After a retry or retry-all, the list and the sidebar / alert counts refresh.

**Email templates**
- AC-24.11 The templates list shows Template (link; the Default row has the sub-line "Layout around every email"), Subject ("—" when it has none) and Last edit (date, time and editor's email, or "Predefined").
- AC-24.12 The edit page shows the editor (Content card: subject, body, placeholder chips with "required" on required placeholders, Save, Preview, Send me a test email, and Reset to predefined as a ghost button at the end) beside a Preview card (marked "Sample data"); the two stack on a narrow screen. Until the admin clicks Preview the card says "No preview yet" (changed after the human's bug list, 2027-01-01; wording decided by the agent: no explanatory copy); editing the subject or body clears the preview as today. The header shows "Predefined wording" or "Edited <date> by <email>". Save, the stale-version reload, test email and reset keep their behaviour and messages.

**Sites**
- AC-24.13 The sites list shows the number of sites shown in the header, "New site" (primary), search (name or address) and "Show inactive" in one bar, and the table Name (link), Address, Status, Last updated and row actions Edit and Deactivate / Activate as ghost buttons named for the site.
- AC-24.14 Deactivating a site with active assignments opens the danger dialog naming the count ("Deactivate and end assignments"), as today; a site without active assignments deactivates directly, as today. Add / edit is the existing sheet.
- AC-24.15 The site detail shows a Details card (Address, "People assigned: N active" counted from current assignments, Updated) and an Assignments card with "Assign employee" (primary, small) in its header and the table Employee (link), Position, Role at site ("—" if none), Start, End ("Ongoing" if none), Status and an End action on active rows. On an inactive site "Assign employee" is not offered, as today.

**All screens**
- AC-24.16 Every status shown on these screens goes through `StatusBadge`; no feature file adds palette classes or a raw file input (ESLint rules from slice 21 apply). The pages stay usable at 390 px (tables scroll horizontally, headers wrap).
