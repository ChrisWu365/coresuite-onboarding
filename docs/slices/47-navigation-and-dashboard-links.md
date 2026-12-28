# Slice 47: Navigation and dashboard links

## Goal
The menu follows the daily work, and every dashboard task opens exactly the people it counted (PRD §16). Builds on the areas of slice 45.

## Scope
- Menu groups: Dashboard; People (Candidates, Employees, Sites); Documents & templates (Contract templates, H&S documents, Email templates); Settings (Members, Email log).
- Each dashboard task and tile opens a list with the same people as its count, or the person when there is one: waiting for a signature, H&S outstanding, expired visa, expired link, onboarding.
- Candidate tabs: In progress (default), Needs you, Waiting on candidate, Finished.
- A browser tab title per page; "Show inactive" kept in the URL, and the search text kept on reload and Back but not in the URL (human, Gate 1a); the same row click in every list; the Employees count matches its tab.
- Deactivate on the detail page everywhere, with a confirmation; the H&S link buttons once on the employee page, with the same warning for both.

## Out of scope
Global search; saved views; notifications; pagination; new URLs; tabs on the employee page.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-28, Gate 1a: all recommended defaults). "Today" is the New Zealand day.

### Menu
- **AC-47.1** Given a member with every permission, then the menu shows: Dashboard; **People** (Candidates, Employees, Sites); **Documents & templates** (Contract templates, H&S documents, Email templates); **Settings** (Members, Email log). A member sees only the items they may open, and a group without items has no heading (AC-31.15).
- **AC-47.2** "Contracts" becomes "Contract templates" and "Email outbox" becomes "Email log" in the menu, page titles, links and messages. The addresses do not change, and old links keep working.
- **AC-47.3** The badge on Candidates shows the number in the "Needs you" tab (AC-47.12) without a search; the badge on Email log shows the failed emails. No badge at 0.

### Dashboard links
- **AC-47.4** Given a task about people with a count of 1, when it is opened, then that person's page opens. This covers every task except "Email failed to send".
- **AC-47.5** Given a task about people with a higher count, when it is opened, then a list opens with exactly the people counted: expired link, to review and ready to activate in Candidates; expired visa, last day passed, contract awaiting signature and H&S outstanding in Employees. The list uses the same rule as the count, so they differ only if the data changed in between.
- **AC-47.6** "Contracts awaiting signature" counts employees, not contracts: someone with two open contracts counts once.
- **AC-47.7** Given a list opened from a task, then it names the filter (for example "Work visa expired") and offers one action to remove it. The filter is in the URL, so reload and Back keep it. An unknown filter value shows the default list. If nobody matches any more, the list says so and offers to remove the filter.
- **AC-47.8** Each workforce tile opens a list with exactly the people counted, also when the count is 1 or 0: Active, Onboarding (the "In progress" tab), Offboarding, and Not assigned to a site (`Active` employees only).
- **AC-47.9** "Email failed to send" counts emails and opens the Email log filtered to failed ones, as today.
- **AC-47.10** A filter reveals nothing the member may not read: visa needs `sensitive_data.read`, contracts `contracts.read`, H&S `hs.read`. Without it the API answers `403` for that filter, and the page shows the default list without naming the filter. A task whose target the member cannot open is shown without a link.

### Candidates list
- **AC-47.11** The list has four tabs with counts: **In progress** (default), **Needs you**, **Waiting on candidate**, **Finished**. Every candidate in progress is in exactly one of "Needs you" and "Waiting on candidate"; "Finished" holds `Active` and `Closed`.
- **AC-47.12** "Needs you" holds candidates to review, candidates ready to activate, and candidates whose link has expired while they still need it (the rule of the dashboard task). Everyone else in progress is in "Waiting on candidate".
- **AC-47.13** Given a candidate with such an expired link, then the row's next step is "Send a new link", shown as work for HR.
- **AC-47.14** An old link with `?status=<status>` still shows the candidates in that status, as a named filter (AC-47.7).

### Lists
- **AC-47.15** The number beside the "Employees" and "Candidates" headings equals the count of the selected tab, under the same search and filters.
- **AC-47.16** The tab, the filters and "Show inactive" (Sites) are in the URL. The search text survives reload, and Back from a detail page, but is not in the URL, because it often holds a name or an email address.
- **AC-47.17** In every list whose rows have a detail page (candidates, employees, sites, contract templates, H&S documents, email templates, and companies in the platform console), a click anywhere on the row opens it. The name stays a real link for the keyboard and for a new tab. A click on another control in the row does only what that control does, and selecting text opens nothing. Members and Email log rows have no page and are not clickable.

### Page titles
- **AC-47.18** Every page sets its own browser tab title, "<page> · CoreSuite", including the platform console, the portals, "not found" and "no access". A detail page uses the name of its record, and the page kind until that has loaded or if it cannot be loaded. Portal titles never contain a person's name.

### Deactivating
- **AC-47.19** Sites, contract templates and H&S documents are deactivated and reactivated on their detail page only; the Sites list keeps "Edit". The reverse action is called "Reactivate" everywhere.
- **AC-47.20** Given "Deactivate", then a confirmation says what follows, and Cancel changes nothing:
  - site: the number of current assignments that will end, if any;
  - contract template: it can no longer be chosen for new candidates and accepts no new version; candidates already invited keep theirs;
  - H&S document: it can no longer be assigned and accepts no new version; existing acknowledgements stay.
- **AC-47.21** Reactivating needs no confirmation. A failed change shows the error and leaves the status as it was. Permissions stay as today: without the manage permission the action is not shown and the API answers `403`.

- **AC-47.26** (added at Gate 1b, 2026-12-28) Given the site dialog showed a number of current assignments, when that number has changed by the time HR confirms, then nothing changes (`409`), and the dialog shows the new number and asks again.

### H&S link on the employee page
- **AC-47.22** "Copy new link" and "Email link" appear once, in the H&S documents card. The "Outstanding" alert at the top links to that card instead of repeating them.
- **AC-47.23** (corrected at Gate 1b, 2026-12-28) Both actions ask for confirmation first and warn that the previous link, including an emailed one, stops working. "Copy new link" adds that a link email still waiting to be sent is cancelled. "Email link" adds that the old link stops working when the email is sent, and that only one email is sent if one is already waiting. Cancel sends and changes nothing.

### Access and browser
- **AC-47.24** New or changed endpoints answer `401` without a session and `403` without the read permission of their area, and never return another company's people.
- **AC-47.25** Browser: HR opens a dashboard task with several people and finds exactly those people, removes the filter, opens a person by clicking the row, and goes back to the same tab and search; HR deactivates a site from its page after confirming.

### Changes to earlier criteria
- **AC-23.2 to AC-23.4**: the link targets are replaced by AC-47.4 to AC-47.9, and the contracts count by AC-47.6.
- **AC-23.10**: the Candidates badge counts "Needs you" instead of only candidates to review.
- **AC-22.6**: the alert links to the H&S card instead of offering "Copy a new link".
- **AC-22.12**: four tabs replace one tab per status. **AC-22.13**: a new next step for an expired link (AC-47.13).
- **AC-01.34, AC-24.14**: a site is deactivated from its own page, and always after a confirmation, also when it has no assignments (AC-47.19, AC-47.20). **AC-21.8**: the site dialog keeps its danger button.
- **AC-05.19, AC-12.13**: deactivating an H&S document or a contract template now asks for confirmation; its effect is unchanged.
- **AC-46.6**: a closed candidate is found under "Finished". **AC-46.30**: with more than one person, the list holds only those whose last day has passed, not everyone in offboarding.
