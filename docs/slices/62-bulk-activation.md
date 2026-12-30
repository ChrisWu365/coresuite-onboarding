# Slice 62: Activating several candidates

## Goal
HR activates several candidates who are ready in one step (PRD §17). Split from slice 53 on 2026-12-29.

## Scope
- Select people who are ready to activate in the candidate list: rows, a page, or everyone who is ready in the list (up to 500).
- Activate them after a check that names everybody. Every rule of the single activation holds for each person; the result names who was activated and who was not, and why.

## Out of scope
Activating with an override reason; bulk closing or approval; new rules for who may be activated; a job table or a run in the background; giving the new employees a site in the same dialog (the employee list does that, slice 53).

## Domain invariants
- The single and the bulk activation decide and write with the same code.
- Each person is one transaction: a refusal or a failure of one never undoes or blocks another.
- Nobody is activated whom the check did not name as "will be activated".
- Repeating a request never creates a second employee, a second history entry or a second email.

## Acceptance Criteria

Status: **CONFIRMED (gate policy, 2026-12-30)**: decided by the agent in autonomous mode, not approved by the human.

### Selecting
- **AC-62.1** Given a member who may activate (`candidates.manage` and `sensitive_data.read`), then in the tabs "In progress" and "Needs you" and in the list of people ready to activate, each person who is ready has a checkbox named after them, and the header has one for the ready people of the page. Everyone else has an empty cell. Other tabs and filters, a page with nobody ready, and members without both permissions have no checkboxes.
- **AC-62.2** Given someone is selected, then the bar of AC-53.2 shows the number, how many are not on the page, "Activate", and "Clear". It shows on every tab, so that a selection is never hidden.
- **AC-62.3** The selection stays when the tab, search, order or page changes and when HR opens a candidate and comes back. It ends with "Clear", a reload, a change of company, or a change of what the member may do or see (AC-55.25). It is separate from the selection of employees. Nobody can be ticked while the rows shown are not yet those of the typed search, tab or page.
- **AC-62.4** Given every ready person of the page is ticked and the list has more, then the bar offers "Select all N ready to activate"; with more than 500 "Select up to 500 of N". The server returns the ids of those who match the same tab, status and search and are ready at that moment, in the order of the list. A failure is shown in the bar and can be tried again. At most 500 people can be selected.
- **AC-62.5** A click on the checkbox or its cell only ticks; a click elsewhere on the row opens the candidate.

### The check
- **AC-62.6** "Activate" first shows a check that saves nothing. It names who will be activated and who will not and why, says how many H&S emails will be sent, that it cannot be undone, that the documents, signed agreements and H&S results move to the new employees, and that it does not look at the documents: HR checks those on each person's page before. The button carries the number ("Activate 12 people"). With nobody left there is no such button.
- **AC-62.7** The check decides with the code of the activation. Reasons: already activated; not ready to activate (any other status); work visa has expired; an employee with this email already exists; the same email as another selected person; not found (without a name, also for people of another company).
- **AC-62.8** Given two selected people have the same email address, then the first of them by name (then the older record) who can be activated will be, and the other is left out with the reason. A former employee can be continued by one person only, because they are found by that address.

### Activating
- **AC-62.9** Only the people the check named as "will be activated" are sent. Each one is decided again under the locks and rules of the single activation, in a transaction of their own, and ends exactly as after a single activation: employee `Active`, documents and signed agreement moved, H&S results recorded, a former employment continued, newer H&S documents assigned, the same history entries.
- **AC-62.10** Given something changed after the check (closed, activated by somebody else, the visa ended at midnight, the email taken), then that person is not activated, the result says why, and everybody else is activated.
- **AC-62.11** Given an unexpected error for one person, then nothing of that person is saved, the result says so, and the others continue. If the error comes while the person is being saved for good, the server looks again and says "activated", "not activated" or "unknown", whichever is true. Given somebody else is working with something this person needs and it is not free within 3 seconds, then the result says that and the others continue.
- **AC-62.12** The page sends at most 25 people per request and shows how many are done ("50 of 118 done"). "Stop" ends the run after the part in work, and the result names who was not tried. The dialog cannot be closed meanwhile; leaving the page is asked about, and says that people already activated stay activated and the rest do not follow. After leaving, no further request is sent.
- **AC-62.13** Afterwards the dialog names everybody again: who was activated and who was not, and why, including the people the check had left out. It links to the employee list, where they can be given a site. The lists, the dashboard and the email log show the new state. People who can never be activated (again) leave the selection when the dialog goes away, also when HR leaves the page: activated in this run, already activated, not ready, not found. The others stay selected, also those a check only named as "will be activated" and those not tried.
- **AC-62.14** Given the connection is lost or the server answers with an error in the middle, then the dialog says how many are known to be activated, for whom the result is unknown and who was not tried, each by name, and offers "Check again". When that check fails too, the lists stay. People already activated then answer "Already activated", in a list of their own. No second employee, history entry or email comes from it.
- **AC-62.15** Given the member loses the permission in the middle, then the server activates nobody more from the next request on, and the dialog says what was done and who was not tried. Given the session ends or the company is closed, then the same holds, and the sign-in or the blocked page takes the place of the app as everywhere; the lists show who was activated.
- **AC-62.16** Given the same people are activated twice at the same moment (two bulk runs, or a bulk run and a single activation), then each gets one employee, both requests answer, and none fails because of the other.
- **AC-62.17** Permissions: the check, the activation and the list of ids need `candidates.manage` and `sensitive_data.read`, as the single activation; otherwise `403` before anything is read. Members limited to sites get `403` (AC-55). The API answers `400` under `candidateIds` for nobody, for more than 500 in a check and for more than 25 in an activation.

### Emails
- **AC-62.18** An activation sends one email with an H&S link when a mandatory document is new or newer than what the person completed, otherwise none. The check counts these people; over 80 it says that the rest may go out on the following days (AC-53.19). The result gives the number really queued.

### Speed
- **AC-62.19** With 500 candidates with documents and H&S results on a developer machine: the check answers within 2 seconds with a number of statements that does not depend on the number of people; one request of 25 activations ends within 5 seconds. The server starts no further person after 20 seconds and answers with the rest as not tried, which the page sends again. Other requests, also other activations, are answered meanwhile.

### Changes to earlier criteria
- AC-17.7: two people activated at the same moment could wait for each other forever (a database deadlock, one request failing) when both had completed the same H&S document. The activation now locks the documents before it writes the results.

## Comparison with other products
Looked up on 2026-12-30 (search excerpts, pages not read in full):
- **Activating several people**: [Greenhouse Onboarding](https://support.greenhouse.io/hc/en-us/articles/360029352891-Onboard-pending-hires-in-bulk) turns several pending hires into new hires: a filter for those who are ready, a preview, then one button. People who cannot be processed, for example because the email exists, are dropped and the rest goes through. We do the same, but name them before the action as well as after it, and in the dialog instead of an email.
- **Mixed results**: [SAP Fiori](https://www.sap.com/design-system/fiori-design-web/v1-154/foundations/best-practices/global-patterns/messaging/processing-multiple-items) warns before the action about items it cannot be applied to and explains each one afterwards. It keeps the items selected; we drop those who were activated, because nothing in this list can be done with them any more.
- **Undo**: [Nielsen Norman Group](https://www.nngroup.com/videos/bulk-actions-design-guidelines/) prefers undo to a confirmation. An activation cannot be undone, so the check with names takes its place.

From general knowledge, not looked up: showing progress and sending the work in parts from the page is what file uploads do.

## Gate decisions
Decided by the agent in autonomous mode, not by the human.

| # | Decision | Practice and reason |
|---|---|---|
| 1 | Each person is one transaction, not one for all. | Partial success per item is the usual practice for bulk endpoints. One for all would undo everybody for one unexpected error and hold the rows of up to 500 people and the H&S documents for half a minute. *Root-cause fix.* |
| 2 | The page sends parts of 25 and shows progress; the server also stops starting people after 20 seconds. No background job. | A lost connection leaves at most 25 people unknown, access is checked again for every part, and no request comes near a time limit. A job table was excluded by the scope. |
| 3 | Only people the check named as "will be activated" are sent; slice 53 sends the whole selection again. | An activation cannot be undone, so nobody is activated whom HR saw as left out. |
| 4 | Checkboxes only for people who are ready, in "In progress", "Needs you" and the "ready" list. | A tick that can only end as "left out" helps nobody. |
| 5 | "Select all N ready to activate" uses a list of ids from the server (slice 53) that holds ready people only; the page gets N as one more count. | The set cannot grow between looking and acting. |
| 6 | *New rule.* Two selected people with one email address: the first by name, then the older record, who can be activated is activated. | A fixed, visible order; the check and the action agree on it. |
| 7 | Waiting for a lock ends after 3 seconds (per lock) with a reason, in the bulk action only; the single one keeps the 15 seconds of every request. | A PDF being made can hold a record for 45 seconds; the other people should not wait for it. |
| 8 | Everyone who can never be activated (again) leaves the selection, not only the activated. | They would come back in every check. Changed after the review. |
| 9 | The check says that it does not look at the documents. | AC-17.2 has HR verify each person's documents before activating; the bulk action must not suggest that it did. |
| 10 | The order of the locks in the activation changes: documents before acknowledgements. | Two activations at the same moment could deadlock. Lock ordering is the standard cure. *Root-cause fix*, in the shared code. |
| 11 | A "Stop" button during a run, which ends it after the part in work. | A run of 500 can take more than a minute, cannot be undone, and its dialog cannot be closed. Added after the review. |
| 12 | The check tells the reason "work visa has expired". | Only members who may see it (`sensitive_data.read`) can start the check, as in the single activation. |
| 13 | AC-17.7 (confirmed) is made stricter, see "Changes to earlier criteria". | It promised that two simultaneous activations work; for two different people they could fail. |

Review (`gate-reviewer`, 2026-12-30): 1, 2, 3, 5 and 7 agreed. 4, 6, 9 and 12 are `HUMAN` topics (screen, new rule, the check of the right to work, sensitive data) that the reviewer agreed with and the agent decided under §0. 8, 10 and 11 were disagreed and changed. The review confirmed the deadlock and found a lock cycle of three parties in the first new order, a failed commit reported as "nothing saved", and a run that went on after leaving the page; the design was changed for each. The second round agreed with 8, 10 and 11 after three corrections (reading again after a failed commit, who leaves the selection, no checkbox for people who are not ready), which are made.
