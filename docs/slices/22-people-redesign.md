# Slice 22: People redesign: employees and candidates

## Goal
HR admins find a worker or candidate quickly and see at a glance where they stand and what to do next: the employees and candidates lists and detail pages follow the approved prototypes (`docs/design/prototype/`; PRD §11).

## Scope
- Employees list (`Main.dc.html`): status tabs with counts (Current, Active, Onboarding, Offboarding, Inactive) replacing the filter pills, search and site filter in the same bar, compact rows with avatar initials, sites as chips and "Not assigned" highlighted.
- Employee detail (`EmployeeDetail.dc.html`): no tabs. Header with identity, status, position, start date, phone, email, sites, the candidate-record link and the actions (Start / Complete offboarding, Edit profile); a warning alert when something is outstanding; assignments, contracts, H&S documents and documents in the main column; personal details, emergency contact, payroll and right to work, and history (latest three, "Show all") in the side column.
- Candidates list (`Candidates.dc.html`): status tabs with counts, search, the add-candidate sheet in sections with its "Candidate created" result (`NewCandidate.dc.html`).
- Edit profile sheet (`EditProfile.dc.html`): the ten fields in three sections (Employment, Personal details, Emergency contact), "(optional)" in optional labels.
- Candidate detail (`CandidateDetail.dc.html`): header with identity, status and the next action for the current status, onboarding progress, submission link panel, submitted details with follow-up highlights, agreement, signature, induction, documents and history.
- Built on the slice 21 components; every existing action, dialog, sheet and state keeps its behaviour.

## Out of scope
API, schema or workflow changes (status counts are computed from the lists the pages already load); pagination; new actions; masking IRD number or bank account (shown in full today, AC-10.16).

## Acceptance Criteria

Status: **CONFIRMED** (human, Gate 1a, 2026-12-13; the five recommended defaults accepted).

### Employees list
- **AC-22.1** Given the employees page, when it loads, then it fetches the employee list once without a status or site filter and shows the tabs Current, Active, Onboarding, Offboarding and Inactive, each with its count; Current (the default) holds every employee who is not Inactive. Choosing a tab filters the loaded list without a new request.
- **AC-22.2** Given the filter bar, then search (name, email or position) and the site filter (All sites, each active site, Not assigned) sit beside the tabs; Not assigned keeps employees without an active assignment. Each tab's count is the number of rows that tab would show with the current search and site filter.
- **AC-22.3** Given an employee row, then it shows avatar initials, the name as a link to the detail page, position, active sites as chips (or "Not assigned" in the warning colour with text), the status badge and the start date (or the empty-cell dash).
- **AC-22.4** Given no employees, an empty tab, no search match, a loading list or a failed load, then the page shows the empty state, the "no match" message, the loading state or the load error with Retry, as today.

### Employee detail
- **AC-22.5** Given an employee, when the detail page opens, then there are no tabs and the header card shows the avatar, name, status badge, "position · started <date>" with a "Candidate record" link to `/candidates/<candidateId>`, phone, email and active sites (or "Not assigned"), and the actions: Start offboarding / Complete offboarding (when allowed today) and Edit profile (primary). The breadcrumb leads back to Employees.
- **AC-22.6** Given an employee with an outstanding item (an H&S acknowledgement that is Pending and not superseded, or a contract in Sent), then a warning alert under the header names it (one item: its title; several: the count, e.g. "2 H&S documents and 1 contract are waiting"); with nothing outstanding there is no alert. When an H&S document is outstanding, the alert offers "Copy a new link", which opens the same dialog as the H&S documents card (the same component, not a new action).
- **AC-22.7** Given a wide screen, then the main column holds Site assignments, Contracts, H&S documents and Documents, and the side column Personal details, Emergency contact, Payroll & right to work (read-only, values as today) and History; on a narrow screen the side column follows the main column.
- **AC-22.8** Given the H&S documents card, then its header shows "<n> of <m> outstanding" when any is outstanding (superseded rows do not count).
- **AC-22.9** Given an employee history of more than three events, then History shows the latest three and a "Show all <n> events" button that reveals the rest (and turns into "Show fewer"); three or fewer show no button.
- **AC-22.10** Given Complete offboarding, then its confirm button is the danger button (it cannot be undone); its behaviour is unchanged.

### Edit profile sheet
- **AC-22.11** Given Edit profile, then the ten fields sit in three titled sections (Employment: full name, email, position title, start date; Personal details: date of birth, phone, address; Emergency contact: name, phone, relationship); optional labels end in "(optional)", required ones carry no marker; validation, server field errors, the error alert, the saving state and close-blocking behave as today.

### Candidates list
- **AC-22.12** Given the candidates page, when it loads, then it fetches the list once without a status filter and shows All plus a tab per status (workflow order) with counts following the search; Pending review and Ready for activation show their count in the warning tone when above zero. Choosing a tab filters without a new request.
- **AC-22.13** Given a candidate row, then it shows avatar initials, the name as a link with the email below, job role, status badge, Next step, Submitted date (or the dash) and Created date. Next step by status: Invited "Waiting for details", Details submitted "Processing", Pending review "Review details" (accent), Contract ready "Waiting for signature", Contract signed "Waiting for H&S induction", Ready for activation "Activate worker" (accent), Active "Done", Rejected "Closed".
- **AC-22.14** Given New candidate, then the sheet groups the fields in Candidate (preferred name, email, mobile phone optional) and Offer (job role, pay rate, start date, contract template), then the review and send-email checkboxes; after creating, the same sheet becomes "Candidate created" with the link, Copy link, the expiry in NZ time, whether the email was sent, the "cannot be shown again" note and Done as the only button. Validation and errors behave as today.
- **AC-22.15** Given empty, filtered-empty, no-match, loading or failed states, then they behave as today.

### Candidate detail
- **AC-22.16** Given a candidate, then the header card shows avatar, name, status badge, "job role · $<rate> per hour · starts <date>" and the actions allowed in the current status, as buttons in the header: Pending review → Reject (danger), Request changes, Approve & Generate Contract (primary); Ready for activation → Activate worker (primary); Regenerate link in Invited, Contract ready and Contract signed (the backend already allows Contract signed; the page now offers it too, so a signed candidate who lost the link can still reach the H&S induction). Each opens the same dialog as today with the same result.
- **AC-22.17** Given a candidate that is not Rejected, then the header shows a seven-step progress bar (Invited, Details, Review, Agreement, Signed, Induction, Activated): the step being waited on is current (`aria-current="step"`), earlier steps are done; Invited → Details, Pending review → Review, Contract ready → Signed, Contract signed → Induction, Ready for activation → Activated, Active → all done. A Rejected candidate shows no progress bar. When review was not required, the Review step reads "Review skipped" in muted text without a tick.
- **AC-22.18** Given Pending review with health answers the server marks `needsFollowUp`, then a warning alert names how many and which; given Ready for activation, an info alert says "Ready to activate" (changed after the human's bug list, 2027-01-01; wording decided by the agent: no explanatory copy).
- **AC-22.19** Given the main column, then it shows the submitted details grouped (Identity, Right to work, Tax and bank, Health declarations) with follow-up answers highlighted and a "Needs follow-up" badge, the submission link panel where it is shown today, the Signature and H&S induction evidence only once they exist (downloads as today), and Documents (upload where allowed today).
- **AC-22.20** Given the side column, then it shows Candidate (email, job role, pay rate, start date, review first, created, link expires), Agreement (template and version, each locked H&S document with its completion, agreement status and download as today) and History with the latest three and "Show all" as in AC-22.9. An activated candidate shows an "Employee record" link to `/employees/<convertedEmployeeId>` beside the Activated badge in the header.

### Every page
- **AC-22.21** Given any action, dialog, sheet, download or upload on these four pages, then it behaves as before the slice (same requests, same results, same error handling); only layout and presentation change, built from the slice 21 components and tokens (no palette classes, no new dependency).
