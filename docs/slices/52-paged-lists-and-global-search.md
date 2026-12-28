# Slice 52: Paged lists

## Goal
People are found quickly in a company with 200 current workers and years of records (PRD §17).

## Scope
- Employees and candidates load in pages; search within the list, filters, counts and sorting run on the server and agree with each other.
- The two dialogs that offer employees to choose from no longer depend on the paged list.
- A measured target with test data for the largest expected company.

## Out of scope
- **Global search**: moved to [slice 59](59-global-search.md) on 2026-12-29, so that this slice is reviewable in one sitting. The file keeps its name so that links stay valid.
- Saved views; search inside files; a separate search engine; paging of sites, templates and H&S documents (tens of rows); bulk actions (slice 53).

## Acceptance Criteria

Status: **CONFIRMED** (autonomous mode, `docs/rules/06-gate-decisions.md` §0, 2026-12-29; not approved by the human).

### Pages
- **AC-52.1** Given more than 50 employees or candidates match, then the list shows 50 and says "Showing 1–50 of N", with Previous and Next. Going through every page shows each matching record exactly once, as long as no record changes in between. With one page there is no Previous / Next.
- **AC-52.2** The page is in the URL, so reload and Back from a detail page keep it. Changing the tab, a filter, the sort order or the search text returns to page 1.
- **AC-52.3** Given a page past the end (an old link, or records that left the list), then the list says so and offers "Back to the first page". A page that is not a whole number from 1 to 1,000,000 is `400` from the API; in the URL it falls back to page 1.

### Search, filters, counts, order
- **AC-52.4** Search matches a part of the name or of the position, ignoring upper and lower case, also for letters with macrons (`ā` = `Ā`). `%`, `_` and `\` are ordinary characters. Surrounding spaces are ignored. A plain letter does not match its macron letter (`Hemi` does not find `Hēmi`), as today.
- **AC-52.5** Given a whole email address (any case, surrounding spaces ignored), then the person with it is found. A part of an address finds nobody by email, because addresses are encrypted; the search field and the "no match" message say that the whole address is needed.
- **AC-52.6** Search looks through all records of the selected tab and filters, not only the page shown. Search text longer than 254 characters is `400`, and the field does not accept more.
- **AC-52.7** Each tab's count is the number of records it would list under the same search and site filter (the tabs are hidden while a named filter is on), and the number beside the heading is the count of the selected tab, or of the named filter (AC-47.7, 47.15 continue to hold). No count depends on the page.
- **AC-52.8** Order: employees by "Newest first" (default), "Name" or "Start date, latest first" (no start date comes last); candidates by "Newest first" (default), "Oldest first" or "Name". Names sort alphabetically, ignoring case, with macron letters beside their plain letter. Equal values keep a fixed order. The order is in the URL; an unknown value there is the default, and `400` from the API.
- **AC-52.9** The dashboard links, `?status=`, `?site=` and `?task=` work as before (slice 47), with the same permissions (AC-47.10), and combine with search, order and pages. A named task still replaces the tabs and the site filter. A `?site=` that is not an active site still shows all sites.
- **AC-52.10** While the next result loads, the previous rows stay, marked as loading, and a count that belongs to another filter is not shown as the new filter's count. A failed load shows the error with Retry; an answer to an older search never replaces a newer one, and Previous / Next wait until the typed search is answered.
- **AC-52.11** The search text is not in the browser URL (AC-47.16) and not in any log entry, neither the API's nor the web server's error log.

### Choosing employees in dialogs
- **AC-52.12** "Assign H&S document" and "Assign employee" (site page) offer every employee who can be chosen, not one page, by name. The H&S dialog offers `OnboardingInProgress` and `Active`, as before. The site dialog no longer offers `Inactive` employees, whom the server always refused.
- **AC-52.13** The choices contain id, name, position and status only, need `employees.read`, and hold only the open company's people.

### Speed
- **AC-52.14** Given a company with 200 current and 1,800 former employees and 3,000 candidates, then every list request (each tab, search, order, task filter, last page) and the choices answer within 300 ms (median of repeated requests, after a warm-up, in the integration test host with PostgreSQL), and one page of a list is at most 50 rows. The number of database statements does not grow with the number of records.

### Changes to earlier criteria
- **AC-22.1, AC-22.12**: tabs are no longer switched without a request; the server answers each tab.
- **AC-02.8, AC-03.1**: the lists return one page of the records instead of all, still newest first by default.
- **AC-03.5, AC-22.2**: search runs on the server. A part of an email address used to match, because every record was loaded into the browser; it no longer does (AC-52.5).

### Empty lists
- **AC-52.15** An empty company says "No employees yet" / "No candidates yet" when no search or filter is on. A search without a match says so (AC-52.5). A named filter with nobody left keeps "Nobody is on this list any more." with Remove filter (AC-47.7).

## Gate decisions
All decided by the agent in autonomous mode (2026-12-29), after a `gate-reviewer` pass.

| # | Decision | Reason | Kind |
|---|---|---|---|
| 1 | Page numbers with 50 rows (offset paging), as the email log does | Established for admin tables of a few thousand rows; keyset paging gives no page number and no "last page" | root-cause fix |
| 2 | Email matches only as a whole address, through the existing blind index | A partial match would need every address decrypted per keystroke, or an index of address fragments that weakens the encryption (`01-backend-dotnet.md` §5) | root-cause fix |
| 3 | A separate `GET employees/choices` for the two dialogs | Paging a multi-select loses "Select all listed"; the people who can be chosen are the current workers (about 200), so the list stays bounded | root-cause fix |
| 4 | Search text goes to the API in the query string of a `GET` | A list read is a `GET`; the API does not log query strings (guarded by a test); the reviewer found that Caddy writes the full address of a failed request to its error log, so the query is filtered out there | root-cause fix |
| 5 | One order parameter with fixed directions, shown as a select | Fewer states than sortable columns and usable on a phone; column headers can be added later | root-cause fix |
| 6 | No migration and no new index unless the target is missed | Every query already filters by an indexed tenant; a scan of 3,000 rows takes a few milliseconds | root-cause fix |
| 7 | Global search becomes slice 59 | Asked for by the human for this run | scope |
| 8 | The total comes from the same counts as the tabs where a tab is asked for | Two separate counts could disagree after a change in between | root-cause fix |

The reviewer answered `HUMAN` for 2 (privacy, changes an earlier criterion) and 7 (scope). 7 is the human's instruction; 2 is decided by the agent under §0 and listed in the notes for the human.
