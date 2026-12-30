# Slice 59: Global search

## Goal
A member finds a person, a site or a document from every page (PRD §17). Split from slice 52 on 2026-12-29.

## Scope
- One search box, reachable from every page of the company workspace, for five areas: employees, candidates, sites, H&S documents and contract templates.
- Each area needs its own `read` permission, decided by the server.
- One read endpoint. No new table, no migration, no new package.

"Documents" means the company's own documents: the titles of H&S documents and contract templates. **Files of a person are not searched**: a file name can name an illness, and which file a member may read depends on the kind of file.

## Out of scope
Files of persons; search inside files; a search engine; saved or recent searches; commands or actions in the box; email templates, members and other settings; the platform console.

## Acceptance Criteria

Status: **CONFIRMED** (gate policy, 2026-12-30, autonomous mode; not approved by the human)

### Who finds what
- **AC-59.1** Given a member who holds `employees.read`, `candidates.read`, `sites.read`, `hs.read` or `contract_templates.read`, then the search answers for exactly the areas they hold. An area they do not hold is absent from the answer and from the box, whether or not something matches there. A member who holds none of the five has no search button and the shortcut does nothing.
- **AC-59.2** Given a member limited to sites, then the search finds only the people and sites their lists show, and the numbers count only those: not a person of another site, one whose assignment ended or one without a site; a person who starts there later is found, as in the list. A whole email address of a person they do not see finds nobody. Candidates and contract templates are absent; H&S documents are found by title. When people or sites are searched, the box says that it covers the people at their sites; a limited member without any site reads that no site is given yet (AC-55.24) instead of only "no match".
- **AC-59.3** A result shows only what the lists show: name, position and status of a person; name, address and status of a site; title and status of a document. No email address, date or id is shown, and a search writes no entry into the view log or the history, as the lists do not.
- **AC-59.4** No session is `401`; another company's records are never found.

### Matching and order
- **AC-59.5** The rule is the one of the lists (AC-52.4, 52.5): a part of the name or position, ignoring case, with `%`, `_` and `\` as ordinary characters, or a whole email address. A part of an address finds nobody, and the box says that the whole address is needed. Sites match by name or address, documents by title.
- **AC-59.6** Fewer than 2 characters after trimming are not sent, and the box says so; the API answers `400` under `search`, as for more than 254 characters or a NUL character.
- **AC-59.7** Former employees, finished candidates and inactive sites and documents are found and carry their status. Order inside an area: first a whole email address or a name in which a word starts with the text (a word starts at the beginning or after a space, hyphen, apostrophe or opening bracket), then another match in the name, then a match in the position (or site address) only; within each of these current before former, finished or inactive, then by name.
- **AC-59.8** Each area shows at most 5 results. With more, it says how many match and links to the full list: employees "current" and "former" apart, candidates "in progress" and "finished" apart, so each link opens a list with exactly the number it names. Sites open with the text and, when inactive ones match, with "Show inactive" on. The two document lists have no search field and few rows, so their link opens the whole list and says so.

### Privacy
- **AC-59.9** The text typed into the box is not in the browser's address, not in the page title and not in the history entry of the page behind it. A link to a list hands the text to that list, which keeps it as if it had been typed there (AC-47.16: in the history entry, never in the address). Closing the box forgets text and answers.
- **AC-59.10** The text is in no log of the api, no metric label and no error message, also when the search fails or is cancelled, and not in the web server's log (AC-52.11).

### Speed and state
- **AC-59.11** One request per pause in typing (300 ms). A newer text cancels the older request, and its query stops in the database. With 200 current and 1,800 former employees and 3,000 candidates every search answers within 300 ms (median, measured as in AC-52.14), and the number of statements does not grow with the records.
- **AC-59.12** An answer to an older text never replaces a newer one. From the first changed character until its answer, the results shown are marked as old; Enter then opens nothing but sends the text at once. After 3 seconds without an answer the box says that it is still searching and offers "Try again"; a failed search says so with Retry. A server error or a lost network is repeated twice by itself first, so "still searching" can come before "failed". One failed area fails the whole search. If the box itself cannot be loaded, the page stays as it is, with its typed input, and says so.
- **AC-59.13** Given nothing matches, then the box says so, names the areas it searched and gives the email hint when people were searched.
- **AC-59.14** Given the member's role, limit or sites change, then the box empties itself and its answers are forgotten as soon as an answer names the new access version (AC-55.25); the next search answers under the new access. It says that the access has changed. Losing all five areas closes the box. Changing the company is a full page load and leaves nothing. A result that was deleted or left the member's sites meanwhile opens the usual "not found" page.

### Keyboard, screen reader, phone
- **AC-59.15** The box opens with a visible button (sidebar, icon rail, and the bar on a phone) and with Ctrl + /. The shortcut goes by the character "/", so it works on layouts that need Shift for it, and is Ctrl on a Mac too. It does nothing while the focus is in a field or a dialog, menu, question or the phone drawer is open.
- **AC-59.16** The first result is active as soon as an answer arrives. Down and Up move through results and links (and wrap), Enter opens the active one, Escape closes the box and the focus returns to where it was. Enter and arrows that belong to an input method (composition) are left alone. Ctrl or middle click opens a result in a new tab. The links to lists always open in the same tab, because a new one could not receive the text.
- **AC-59.17** The box follows the combobox pattern of the WAI-ARIA guide: the field has the focus, results are options in named groups, and the number of results, "no match" and failures are announced.
- **AC-59.18** Given a form with unsaved input on the page, when a result is opened, then "Discard changes?" is asked. "Keep editing" leaves the page as it was, with the focus back where it was before the box opened. A running import asks its own question (AC-54.24).

## Comparison with other products
Looked up on 2026-12-30: Chrome and Firefox both use Ctrl + K themselves (address bar, search field), and Firefox uses "/" for quick find ([Chrome](https://support.google.com/chrome/answer/157179?hl=en), [Firefox](https://support.mozilla.org/en-US/kb/keyboard-shortcuts-perform-firefox-tasks-quickly)). Linear opens a command menu with Cmd/Ctrl + K ([guide by a third party](https://www.pie-menu.com/shortcuts/linear)). For BambooHR and Employment Hero no public description of their search was found. The rest is general knowledge, not looked up.

| Pattern | Others | Here |
|---|---|---|
| Box in the middle, opened by button and shortcut | Linear, GitHub, Slack | Same. The app has no top bar, so a field that is always visible would need one |
| Ctrl + K | Linear, Slack and many others | Not followed: the browser owns it. Ctrl + / is in neither browser's list |
| "/" alone | GitHub, Gmail | Not followed: Firefox uses it, and WCAG 2.1.4 wants single-key shortcuts to be switchable |
| Results grouped by kind, few each, link to the full list | Common in HR and CRM products | Same |
| Commands and recent searches in the box | Linear, Slack | Not followed: out of scope, and recent searches would store names |

## Gate decisions
Decided by the agent in autonomous mode (`docs/rules/06-gate-decisions.md` §0); not approved by the human.

| # | Decision | Reason | Kind |
|---|---|---|---|
| 1 | "Documents" = titles of H&S documents and contract templates; no files of persons | File names can hold health details; the right to a file depends on its kind | root-cause fix |
| 2 | `GET api/admin/search?search=`, `[AnyMember]`, `[OpenToSiteLimited]`; an area without permission is `null` | A read is a `GET`; logs already leave the query out (AC-52.11, guarded in CI); answers are `no-store` | root-cause fix |
| 3 | No search or trigram index | Measured lists of this size answer in under 70 ms | root-cause fix |
| 4 | Former employees and finished candidates are found, after current ones that match equally well | HR looks up former workers for references and rehire; the lists show them too | root-cause fix |
| 5 | Start of a name's word, then name, then position; current before former inside each (changed after the review: current came before the word start) | "Li" must show the former worker Li Wei above the current Oliver | root-cause fix |
| 6 | Up to two links per area of people, always in the same tab | The lists have no "all" tab, so one link with one number would not match what it opens | root-cause fix |
| 7 | Ctrl + / as the shortcut | See the comparison | root-cause fix |
| 8 | First result active at once | A quick search is typed and confirmed with Enter; opening a wrong page changes nothing | root-cause fix |
| 9 | At least 2 characters | Two-letter names exist (Li, Bo); one Latin letter matches nearly everybody. Limit: a surname written as one Chinese character needs a second character | root-cause fix |
| 10 | A changed access empties the typed text too, although the shell keeps typed input elsewhere | Asked for in the brief; the text can hold a name the member may no longer look for | root-cause fix |

The `gate-reviewer` answered `HUMAN` for 1, 2, 4, 7 and 9 (privacy, permissions, a rule the PRD does not state, a new screen) and agreed with the choices; the agent decided them under §0. It disagreed with 5 and 6, which were changed, and found six gaps in the design, all closed in `.ai/slices/59.md`. It preferred to keep the text for 10.
