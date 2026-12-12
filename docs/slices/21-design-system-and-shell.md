# Slice 21: Design system and app shell

## Goal
Every admin page uses one design system (tokens, typography and shared components from `docs/design/`) and the new app shell, so the whole product changes look at once and later slices only rework page layouts (PRD §11).

## Scope
- Design tokens in `frontend/src/index.css`: the shadcn theme variables mapped to the tokens in `docs/design/README.md` (background, surfaces, borders, three text levels, accent, five status tones, radius).
- Inter (400, 500, 600) self-hosted from the app's own origin.
- Shared components in `src/components/ui` or `src/components/layout` (`DesignSystem.dc.html`, `Forms.dc.html`, `ActionResult.dc.html`; a shared file field replacing the bare file inputs; every form and dialog is mapped to its pattern in `docs/design/README.md`): `PageHeader`, `Card` (with header and actions), `StatusBadge` with one tone map for every domain status (table below), `Field` (label above / beside value), `Alert`, `EmptyState`, `Tabs`, and the restyled `Button` (primary, secondary, ghost, danger), `Table`, `Input`, `Textarea`, `Switch`, `Dialog`, `Sheet` and native selects.
- App shell: sidebar on the Background colour with the current groups, collapsible to a 64 px icon rail, a drawer below 1024 px; the sticky top bar removed, breadcrumb and actions move into `PageHeader` (replaces `HeaderAction`).
- Every existing admin page and the router defaults (`RouteError`, `PageNotFound`, auth callback states) move to the shared components, keeping today's layouts: the 8 badge components, the 28 copied card class strings and the mixed `h1` sizes go.
- `docs/rules/02-frontend-react.md` §3 rewritten to the new system; `docs/design/**` added to the Sonar exclusions in `.github/workflows/ci-cd.yml` (reference prototypes, not product code).

## Out of scope
New page layouts (slices 22-25); the public candidate and H&S portals (slice 25); navigation count badges and any API change (slice 23); dark mode; pagination; new npm packages.

## Status tones

Labels stay as they are today; only the colour source changes. Two tones change on purpose (marked ★): an inactive template or document is not an error.

| Status | Tone |
|---|---|
| Candidate: Draft | Neutral |
| Candidate: Invited, Details submitted, Pending review, Contract ready | Warning |
| Candidate: Contract signed, Ready for activation, Active | Success |
| Candidate: Rejected | Danger |
| Employee: Onboarding in progress, Offboarding in progress | Warning |
| Employee: Active | Success |
| Employee: Inactive | Neutral |
| Assignment: Active / Ended | Success / Neutral |
| Contract: Draft, Ready to send, Cancelled | Neutral |
| Contract: Sent | Warning |
| Contract: Signed | Success |
| Contract: Expired | Danger |
| Contract template, H&S document: Active | Success |
| Contract template, H&S document: Inactive ★ | Neutral (today red) |
| Site: Active / Inactive ★ | Success / Neutral (today red; same reasoning, added in Phase 3 and flagged at Gate 2) |
| H&S acknowledgement: Acknowledged / pending / Superseded | Success / Warning / Neutral |
| Email: Pending / Sent / Failed / Cancelled | Warning / Success / Danger / Neutral |

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-13; all five open questions answered with the recommendation).

- **AC-21.1** Given any admin page, when it renders, then its background, surfaces, borders, text, accent and status colours come from the theme tokens, with the values in `docs/design/README.md`; no file under `src/features` or `src/components/layout` uses a Tailwind palette colour class (`slate-`, `gray-`, `zinc-`, `indigo-`, `blue-`, `green-`, `emerald-`, `amber-`, `red-`, `rose-`), except the public portals (`src/features/hr/portal`, `src/features/hr/hs-portal`), which move in slice 25.
- **AC-21.2** Given any admin page, then text uses Inter served from the app's own origin (no request to a third-party font host), and page titles, section headings, field labels and field values follow the type scale in `docs/design/README.md`; every page title has the same style.
- **AC-21.3** Given any status shown in the admin UI, when it renders, then it goes through the one `StatusBadge` with the label it has today and the tone in the table above; the 8 per-feature badge components no longer exist.
- **AC-21.4** Given any content section on an admin page, then it is a shared `Card`: white surface, 1 px border, 10 px radius, a header with the section title and its actions on the right, no shadow.
- **AC-21.5** Given any admin page, then a `PageHeader` shows the page title, a breadcrumb on detail pages and the page's actions on the right; the sticky top bar is gone; every action that was in the header slot is still there with the same label and behaviour.
- **AC-21.6** Given a signed-in admin on a screen 1024 px or wider, when they press the collapse button, then the sidebar becomes a 64 px icon rail whose items each have an accessible name and a tooltip, the current page stays marked (`aria-current="page"`), and pressing the button again expands it; the choice is still applied after a reload in the same browser.
- **AC-21.7** Given a screen narrower than 1024 px, when the page loads, then the sidebar is hidden and a menu button in a slim bar above the page opens it as a drawer (wording aligned to the approved design at the audit, flagged at Gate 2); choosing an item navigates and closes the drawer, and Escape or the overlay closes it.
- **AC-21.8** Given any admin page, then buttons use the four variants: one primary button per page area, secondary for other actions, ghost for row actions, danger for destructive actions, which still open their existing confirmation dialog. The confirm button of "Complete offboarding" and "Deactivate site" becomes the danger variant (both cannot be undone).
- **AC-21.9** Given any list or section with no data, a loading state or a load error, then it uses the shared empty-state, loading and `LoadError` presentation with the texts it has today, and Retry still works.
- **AC-21.10** Given any admin page, then body text and labels have at least 4.5:1 contrast on their background, every interactive element shows a visible focus ring when focused from the keyboard, and the sidebar, collapse button and drawer work with the keyboard alone.
- **AC-21.11** Given the 404 page, the route error page and the auth callback states, then they use the new design and keep their Retry / Go home / Sign in again actions.
- **AC-21.13** Given any admin upload form, then its file input is the shared `FileInput`: a drop zone that opens the file picker and accepts a dropped file, the chosen file's name and size with Remove, and the error under the field; the accepted types, size limits and messages stay as they are today. ESLint rejects a raw `<input type="file">` outside `src/components/ui` (portals excepted until slice 25). (Added at Gate 1b, human, 2026-12-13.)
- **AC-21.12** Given the existing routes, actions, dialogs and permissions, when the slice is done, then all still work as before, and the existing unit and E2E suites pass with no assertion removed or weakened (selectors may change where a label or role changes, and each such change is listed at Human Gate 2).

## Decisions (Gate 1a, human, 2026-12-13)

1. **Yes.** Font: self-host Inter as `.woff2` files under `frontend/public/fonts` (no npm package, no third-party request).
2. **Yes.** Remember the collapsed sidebar per browser (`localStorage`).
3. **Yes.** Below 1024 px, the sidebar becomes a drawer opened from a menu button.
4. **Yes.** Guard against drift: after the migration, an ESLint `no-restricted-syntax` rule (no new package) fails on Tailwind palette colour classes in feature code (AC-21.1), measured first per `docs/rules/03-verification.md` §7.
5. **Yes.** The two tone changes marked ★ (inactive template or document neutral, not red).
