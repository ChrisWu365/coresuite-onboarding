# Slice 55: Site supervisors

## Goal
A supervisor sees and handles only the people at their own sites (PRD §17). Builds on slice 35.

## Scope
- A member, or an invitation, can be limited to chosen sites. The limit belongs to the membership; the role still says what they may do.
- Lists, counts, search, dashboard and files follow that limit, enforced by the server and by the database.
- What a limited member handles: assigning H&S documents to their people and emailing them their H&S link.

## Out of scope
Client portals; permissions per record; editing people, sites or offboarding by a supervisor; pay, contracts, personal details and candidates for a supervisor; global search (59) and bulk activation (62), which use the same rule.

## Domain invariants
- A limited member never sees, counts, changes or can test for a person who is not at one of their sites.
- No sites means nobody, never everybody. A missing or unreadable limit means nobody.
- An `Owner` is never limited.
- A new table, query or endpoint is closed to limited members until somebody decides otherwise.

## Acceptance Criteria

Status: **CONFIRMED (gate policy, 2026-12-30)**: decided by the agent in autonomous mode, not approved by the human.

### Setting a limit
- **AC-55.1** Given `members.manage`, when a member is limited to one or more sites, then the Members page shows it to everyone who may read members, with the names of the sites; removing the limit works the same way. Refusals come in this order: no permission 403, a malformed request (over 100 sites, sites without a limit) 400 under `siteIds`, unknown member 404, a role above the caller 403, an Owner or oneself 409, an unknown site 400 under `siteIds`.
- **AC-55.2** Given `members.invite`, an invitation can carry a limit. Whoever accepts it is limited from the first request. Someone who is a member already keeps role and limit. Resending keeps the limit of the invitation.
- **AC-55.3** An `Owner` cannot be limited: 409 for a member, 400 under `siteIds` for an invitation. A limited member cannot become `Owner` until the limit is removed (409).
- **AC-55.4** The rules of AC-35.22 hold: nobody changes the limit of a member whose role holds a permission they lack. Nobody limits themselves (409), because they could not undo it.
- **AC-55.5** A limit without any site can be saved; the page says that the member then sees nobody.
- **AC-55.6** Setting, changing and removing a limit, and inviting with one, write the member history with the names of the sites. Saving the same limit again writes nothing.
- **AC-55.7** The dialog says what the role loses with a limit.
- **AC-55.8** Given existing members and invitations, when the update is installed, then nobody is limited and everybody keeps exactly their access. Rolling the database back is refused, in both modules, while a member or an open invitation is limited.

### What a limited member may do
- **AC-55.9** A limited member holds only those of `employees.read`, `sites.read`, `hs.read` and `hs.manage` that their role gives, whatever else the role holds, also when the role is edited later. `me` says so, so menus, pages and buttons follow.
- **AC-55.10** Every admin endpoint is closed to a limited member (403 `permission_denied`) unless it is marked open. A test fails for an endpoint that is in neither list.
- **AC-55.11** Creating, publishing and (de)activating H&S documents is refused, because it reaches the whole company. Reading them, assigning them to own people and emailing an own person their link works. Copying a link is refused: a copied link opens the person's documents for 7 days without a sign-in, also after the limit changed. "Everyone" means everyone at their sites.

### Whom they see
- **AC-55.12** A person is seen from the moment they are assigned to one of the member's sites, also when the assignment starts later, until the end of its last day in New Zealand. Not seen: ended assignments, people without a site, people who left.
- **AC-55.13** Lists, tab counts, search, pickers, ids for a selection, the people of a site, H&S numbers and dashboard numbers hold only these people. The filter of a foreign site answers like one for an unknown site.
- **AC-55.14** A person of another site, by a guessed id, answers exactly like an unknown id on every endpoint: same status, same body (404; 400 `employee_unknown` when assigning a document; `NotFound` in a bulk result). A foreign site is 404. Every file except those of H&S documents is 403, known or not.
- **AC-55.15** A person at two sites is seen by both supervisors. Each sees only the assignment at their own site and no sign of the other one.
- **AC-55.16** The page of a person shows name, contact and emergency contact, position, status, dates, own-site assignments and H&S. It leaves out documents, history, right to work, payroll, offboarding notes, earlier employment and the link to the candidate, and says that these are hidden.
- **AC-55.17** The dashboard shows own people, people leaving, own sites and the two H&S tasks. The tasks about the right to work and a passed last day are refused as a list filter too (403). Everything else is left out, not shown as zero. Recent activity and the set-up steps are not shown and are refused.

### At once, and never by accident
- **AC-55.18** A removed site, a new limit or a removed limit holds for the next request, whatever page is open. A running data export of someone who is limited meanwhile stops within 30 seconds.
- **AC-55.19** Deactivating a site leaves the limit as it is: the member sees nobody there.
- **AC-55.20** Portals, background emails, start-up, creating a company, data export and the deletion of a company work as before, also while limited members use the system.
- **AC-55.21** Without a stated limit a database connection of the application shows no person at all. A test fails for a new tenant table without a decision.
- **AC-55.22** A limited member of one company who is a full member of another has the limit only in the first.
- **AC-55.23** With 200 current and 1,800 former employees, the lists stay within the target of AC-52.14 (300 ms), for limited and other members.

- **AC-55.27** Before the first day at one of the member's sites, a planned person's phone and emergency contact are withheld, and the page says from when they show.
- **AC-55.28** A person who loses their last own-site assignment while a limited member's request runs is treated as unknown or finished as before, never an error 500. The people of a site never fail when somebody leaves while they are read.

### Screens
- **AC-55.24** A limited member reads "You see the people at your sites" on the dashboard and the employee list. Without any site, or with nobody at them, an empty state says who can change that.
- **AC-55.25** No menu item, button or filter is shown that the server refuses. When a member's access changes while the app is open (limit set, removed, or one site swapped for another), the first answer after the change tells the app, which drops its stored answers and shows the new menu.
- **AC-55.26** Browser: the owner limits an invitation to a site, and a guessed address shows "not found". Changed while building (agent, 2026-12-30): it first asked for the limited member's own view in the browser too. The browser test stack sends no email, so no second account can exist there; that view is proven by integration tests against the real API and database and by component tests, not in a browser. Since slice 64 a browser test covers it too (AC-64.13).

## Comparison with other products
Looked up on 2026-12-30 (search excerpts only, the pages were not opened):
- **Employment Hero** has [work site-based permissions](https://help.employmenthero.com/hc/en-ca/articles/17426704625039-Work-site-based-Permission-settings): "users will only see and manage employees assigned to work sites they have permission to access". The same idea as ours.
- **BambooHR** puts the limit into a [custom access level](https://www.bamboohr.com/blog/permissions-give-you-the-power): only direct reports, or employees of certain divisions, locations or departments. It advises to [preview a level](https://bamboohr.screenstepslive.com/m/53910/l/1975478-creating-custom-access-levels-and-use-cases) before it is given to anyone.

We differ on purpose: the limit is on the member and not on the role, because ten supervisors of ten sites would need ten roles. We have no preview; the dialog says what remains instead.
From general knowledge, not looked up: GitHub and many others answer 404 for a private thing, so that nobody learns that it exists. We do too.

Privacy: [principle 5](https://www.privacy.org.nz/privacy-principles/5/) asks for reasonable safeguards against misuse, and the Privacy Commissioner names [employee browsing](https://www.privacy.org.nz/tuhono-connect/statements-media-releases/commissioner-speech-to-the-2026-national-cyber-security-summit/) as a growing risk. Principles 10 and 11 (use and disclosure) are why a supervisor gets no pay, bank, visa or health details. **Not checked by a lawyer.**

## Gate decisions
Decided by the agent under autonomous mode on 2026-12-30.

| # | Decision | Reason |
|---|---|---|
| 1 | One slice, no split | The rule is one database policy per table and one mark per endpoint. No part of it could ship alone safely |
| 2 | Enforced by row-level security, plus endpoints closed by default, plus reduced permissions. Rejected: a filter on the EF context and a rule in every handler (both *workarounds*: raw SQL or a forgotten line goes around them) | *Root-cause fix*; the established practice for data that must be separated, and already used here for tenants |
| 3 | The limit belongs to the membership, not to the role | Ten supervisors would need ten roles |
| 4 | A role with company-wide permissions may be limited: the rest is ignored, and the dialog says so. Not refused | A role can be edited later, so a refusal would need a second rule; cutting at each request cannot be outrun |
| 5 | Allowed at most: `employees.read`, `sites.read`, `hs.read`, `hs.manage` | Smallest set with which a supervisor can work. Contacts and emergency contacts are part of `employees.read`. More can be opened later one by one |
| 6 | `employees.manage` is not possible with a limit | Whoever assigns sites could extend their own access. HR moves people |
| 7 | Planned assignments count from the day they are entered, but phone and emergency contact show only from the first day (AC-55.27) | The purpose is to prepare the H&S documents before the first day; that needs the name, email and date, not the emergency contact. Not checked by a lawyer |
| 8 | No candidates | They have no site |
| 9 | An `Owner` is never limited | The last person who can undo a limit must stay |
| 10 | Unknown and foreign look the same: 404; a refused endpoint is 403 for every id | Existence is information |
| 11 | Rolling back either migration (Identity or Hr) stops while someone is limited | Dropping the columns would open everything to them |
| 12 | A file or page already sent stays with the reader; only the next request is refused | Nothing can take it back; files are small. The long download, the export, is checked while it runs |
| 13 | A limited member emails H&S links but cannot copy one | A copied link outlives the limit by up to 7 days and signs as the person. HR can still copy one |
| 14 | Nobody limits themselves | They could not undo it |
| 15 | Site names on the Members page: all of them for who may invite or manage members, else only those a limit names | Needed to choose and to read the list; a site name is not about a person. Holds also without `sites.read` |
| 16 | A limited member gets no message about a change of the limit; the notice on the pages names their sites | Smallest thing that works |

Reviewed by `gate-reviewer` (2026-12-30): AGREE for 1 and 2, `HUMAN` for the topics of permissions and privacy (3 to 10, 12; decided by the agent in autonomous mode, not approved by the human), DISAGREE for 11. Its four must-fix points and its options for 7 and 13 were accepted. Its second look found a deadlock in the design (AC-55.28) and a wrong order in AC-55.1; both corrected, no objection left.
