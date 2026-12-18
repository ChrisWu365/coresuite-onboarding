# Slice 41: Log of who viewed sensitive details

## Goal
The business can answer who viewed a person's sensitive details and when (PRD §14, launch checklist: before the first outside customer). Added by the human, 2026-12-17; delivered after slice 40.

## Scope
- A log entry when a member views personal details, health answers or pay rates, or downloads a personal file: who, whose record, which group, when. Never the values.
- Entries belong to one tenant, like every `hr` table (tenant column, row-level security), and cannot be changed or deleted through the application.
- A way for the people allowed to read the log to see it.

## Out of scope
Alerts on unusual viewing; views by candidates and employees of their own details through their links; views from before this slice.

## Depends on
Slice 40: the server decides there, per group (`Personal`, `Health`, `Pay`) and per file, whether details are sent.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-18, Gate 1a: all criteria, with "yes" to the five questions at the end).

"Shown" below means: the server sends the full value to a member.

### Showing details
- **AC-41.1** Given a member with all permissions, when they open a candidate or employee, then the response holds no full value of the groups `Personal`, `Health` or `Pay`. It holds only what the hidden card displays: the partly masked values of AC-28.2, whether a value was provided, whether the visa has expired, and for health the number of answers to follow up. Tests check the response body. The same holds for the answers to changes (approve, request changes, edit, offboarding).
- **AC-41.2** When the member presses "Show" on a card, then the server sends the full values of that card only, and the card shows them. "Hide", leaving the page or reloading removes them from the page; the next "Show" asks the server again. This replaces AC-28.7 "nothing is sent to the server" and AC-28.8 "the API returns the same data as before".
- **AC-41.3** Tax code and KiwiSaver belong to the "Tax and bank" card and are hidden until "Show". The pay rate is hidden until "Show" in the candidate's details, and the page header no longer states it. The approval entry in the history reads "Pay rate changed." without amounts for everyone; the amounts stay in the stored history. This replaces AC-28.1 for these three and the second sentence of AC-31.14.
- **AC-41.4** Forms that need a full value count as showing it: opening "Edit employee" shows date of birth and address, and opening "Approve" shows the pay rate. If the values cannot be loaded, the form says so, offers Retry and cannot be saved, so a missing value never erases a stored one.
- **AC-41.5** Given a member without the group's permission, then "Show" is not offered, and asking the server directly is `403` `permission_denied`, writes no entry and does not tell whether the record exists. With the permission, an unknown record is `404` and writes no entry.
- **AC-41.6** Given "Show" fails, then the card stays hidden and says "The details could not be loaded." with a way to try again.
- **AC-41.7** The dashboard task for expired visas names the person and no longer states the expiry date (changes AC-31.22), so no full value leaves the server without an entry.

### The log
- **AC-41.8** Each time details are shown, one entry is written: the member (account id, and their email at that time), the candidate or employee, the group, the card ("Tax and bank details"), and the time. It never holds a value.
- **AC-41.9** Downloading a personal file writes an entry with the kind of file, not its name. This covers every file of a candidate, employee or contract, and the signed H&S acknowledgement. An agreement counts as `Personal` and `Pay`. Contract templates and H&S documents that belong to nobody are not logged.
- **AC-41.10** Given a new personal link is returned to a member for a candidate, then an entry "Personal link" is written with all three groups, because the link opens everything the candidate entered. Nothing is written when the link only goes out by email.
- **AC-41.11** Given the entry cannot be saved, then nothing is shown or downloaded and the member sees an error: no details without an entry.
- **AC-41.12** No endpoint changes or deletes an entry, and the application's database role may only add and read entries. Entries belong to one tenant, with the tenant column and row-level security; another tenant can neither read nor create them.
- **AC-41.13** Entries are kept without a time limit. A retention period is decided in the privacy review of the launch checklist.

### Reading the log
- **AC-41.14** A new permission `sensitive_views.read` allows reading the log. Only `Owner` holds it; `Admin` and `Member` get `403` and do not see the section.
- **AC-41.15** An owner sees "Who viewed sensitive details" on the candidate's and the employee's page: who, what, and when (New Zealand time), newest first, 20 at a time with "Show more". Owners' own views are listed too. After "Show" or a download on the same page, the list includes the new entry.
- **AC-41.16** The employee's page also lists the views of the candidate record the employee came from, marked "as candidate", because it holds the same person's details.
- **AC-41.17** The section has loading, error with Retry, and empty states. Empty reads "Nobody has viewed these details since this log began."
- **AC-41.18** Browser: an owner opens a candidate, sees the bank account masked, presses "Show" on "Tax and bank", sees it in full, and finds their own entry in the list.

## Questions answered at Gate 1a (human, 2026-12-18: yes to all)
1. Are full values sent only after "Show", with each "Show" logged, and tax code and KiwiSaver hidden as well? Recommended: yes. The alternative, logging each page opening, records people who looked at nothing.
2. Is the pay rate also behind "Show"? Recommended: yes. It costs one click; otherwise every opened candidate page counts as a view of the pay rate.
3. Is the log readable by `Owner` only, on the candidate's and the employee's page, without a separate report? Recommended: yes.
4. Are entries kept without a time limit until the privacy review decides? Recommended: yes. Entries deleted too early cannot be recovered.
5. Is returning a personal link logged as a view of all three groups, and does the dashboard stop stating the visa expiry date? Recommended: yes to both; otherwise these are two ways to see details without an entry.
