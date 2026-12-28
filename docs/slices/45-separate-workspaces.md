# Slice 45: Separate workspaces

## Goal
The platform console, the company workspace and the public portal become three separate areas, each with its own URLs, layout and guard (PRD §16). A person always sees which area and which company they are in, and a link to a record opens that record, also after signing in.

## Scope
- Company workspace under `/app`, platform console under `/platform`, candidate onboarding under `/onboard`. The H&S portal keeps `/hs`.
- One layout and one guard per area, in the area's own layout route; the root route only renders its child.
- The permission of an admin page is declared so that a page without one is refused, not opened.
- Platform console: its own sidebar, the signed-in user, and a switcher to the companies the user belongs to.
- Company workspace: the "Platform" menu item goes; the company menu at the top left always names the company and offers "Platform Admin" to an account with the platform right.
- An account menu at the bottom of the sidebar: Account security, Leave company, Sign out.
- After sign-in the user returns to the page they asked for.
- Old URLs keep working through redirects.

## Out of scope
New menu groups and labels, dashboard links and page titles (slice 47); access to a company the platform administrator does not belong to; billing and subscriptions; screens for platform users, platform activity or system logs; custom roles (slice 35); renaming Employees or Candidates; any change to the steps of the portals; a separate domain per area.

## Domain invariants
- A platform administrator has no access to a company's HR data unless they are also a member of it (slice 34). The switcher gives no new right.
- The API stays the authority on every permission. The guards on screen decide only what is shown.
- The portals need no account: their only credential is the link's token.
- No database, API contract or permission changes. The only backend change is the path in the candidate link.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-28, Gate 1a: all recommended defaults).

### Areas and guards
- **AC-45.1** Given a signed-in member, then every company page is under `/app` (the dashboard is `/app`, a candidate is `/app/candidates/<id>`) and shows the company sidebar, which has no "Platform" item.
- **AC-45.2** Given an account with the platform right, when it opens `/platform` or a company's page there, then it sees the platform console with its own sidebar, holding "Companies" only, and nothing of the company sidebar.
- **AC-45.3** Given an account without the platform right, when it opens a `/platform` page, then it sees "You do not have access to this page.", no platform page content is shown or requested, and there is a link back to `/app`.
- **AC-45.4** Given a member without the read permission of an area, when they open its page by URL, in any letter case, then "You do not have access to this page." shows and the page requests nothing (AC-31.15 under the new URLs).
- **AC-45.5** Given an `/app` page that declares neither a permission nor that it is open to every member, then a test over the whole route tree fails, and the page itself is refused.
- **AC-45.6** Given a visitor without an account, when they open an `/onboard` or `/hs` link, then the portal opens without a sign-in and without any sidebar, as today.

### Switching
- **AC-45.7** Given a member of one company, then the top left names that company. Without the platform right it is plain text and not a menu.
- **AC-45.8** Given a member of several companies, then the company menu lists them as today (AC-29.31, AC-37.12).
- **AC-45.9** Given an account with the platform right, then the company menu also has "Platform Admin", set apart from the companies, also when the account has one company. No other account sees it.
- **AC-45.10** Given the platform console, then its switcher lists only the companies the user is a member of, those without access marked as in AC-37.12. Choosing one opens its dashboard. With no company it lists none and the console still works (AC-34.25).
- **AC-45.11** Given a user who came from company B, when they open the platform console and go back to the company workspace, then B is open, not the first company by name. The console has a direct link "Back to <company>" for this, shown when the user belongs to a company. (Link added at Gate 1b, 2026-12-28.)
- **AC-45.12** Given an account with the platform right on the "suspended", "expired", "no longer have access" or "do not belong to a company" page, then that page offers an "Open Platform Admin" button on its card, and "Platform Admin" in the menu when the page has one. (Button added at Gate 1b, 2026-12-28.)

### Account menu
- **AC-45.13** Given any page of the company workspace, then the account menu shows the user's email and role and offers Account security, Leave company (with today's rules and confirmation) and Sign out. "Leave company" no longer shows outside it.
- **AC-45.14** Given the platform console, then the account menu shows the user's email and offers Account security and Sign out, without Leave company.
- **AC-45.15** Given the collapsed sidebar or the mobile drawer, then the company menu and the account menu work there too, by keyboard as well.

### Sign-in and old links
- **AC-45.16** Given a signed-out user who opens a page under `/app` or `/platform`, filters included, when they sign in, then that page opens. Without a requested page, `/app` opens.
- **AC-45.17** Given a return address that is not a path under `/app` or `/platform` on this site (another site, `//host`, a portal, the callback itself), then it is ignored and `/app` opens.
- **AC-45.18** Given `/`, then `/app` opens. `/?company=<id>`, where the invitation page leads, still opens that company, also through a sign-in.
- **AC-45.19** Given an old admin URL such as `/employees/<id>` or `/candidates?status=PendingReview`, in any letter case, then the same page under `/app` opens with its filters. An unknown URL shows the "not found" page.
- **AC-45.20** Given an `/apply/<token>` link sent before this change, then it opens `/onboard/<token>` and behaves the same, including the expired page that sends a new link. This redirect has no end date.
- **AC-45.21** Given a new, regenerated or resent candidate link, or an approval email, then its link starts with `/onboard/`. H&S links are unchanged.

### Browser
- **AC-45.22** The existing E2E suite passes on the new URLs. New: a signed-out user opens an employee's link, signs in and lands on that employee; an administrator goes from the company workspace to the platform console and back to the same company.

## Changes to earlier criteria
Confirmed with the criteria above.
- **PRD §11 "routes kept"**: replaced by AC-45.1 and AC-45.19.
- **AC-01.10**: the landing page after sign-in is the requested page (AC-45.16). `callback.test.tsx` labels this behaviour AC-21.11, which itself does not change.
- **AC-37.4**: "sees no switcher" becomes AC-45.7: the name shows, without a menu.
- **AC-31.15**: unchanged in meaning; AC-45.4 and AC-45.5 make it hold under `/app`.

## Decisions at Gate 1a (human, 2026-12-28)
1. A new tab opened from an old bookmark shows the company used last in this browser, as today (AC-37.9). The company is not part of the URL.
2. After sign-in without a requested page everyone lands on `/app`. An account with the platform right and no open company finds the "Platform Admin" link there (AC-45.12).
3. The redirects from old admin URLs stay without an end date.

## Notes for Phase 1
- `readPermissionOf` in `area-access.ts` reads the first URL segment and returns "open" when it knows none. Under `/app` that segment is always `app`, so every page guard would open without an error. This has to change together with the move (AC-45.5).
- Update the rules that name the old places: `docs/rules/02-frontend-react.md` (permissions on screens, public pages) and `docs/rules/05-golden-sample.md` (route files).
- About 110 test files open pages by URL. Typed links are checked by the compiler, URLs written as text in tests are not.
- Prototype approved at Gate 1b (human, 2026-12-28): `docs/design/prototype/Workspaces.dc.html`.
