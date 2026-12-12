# Slice 21 retrospective: Design system and app shell

- **Slice doc**: `docs/slices/21-design-system-and-shell.md` (ACs AC-21.1–21.13)
- **Branch(es)**: `feat/21-design-system-and-shell`
- **Delivered**: 2026-12-13 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Prototype before code**: the human asked for a reviewable prototype first; chosen: an HTML design canvas generated from `docs/design/generator` (no new tool, no Figma), over an in-app prototype with `recharts` (recommended). The generator, not the canvas, is the source of truth.
- **Redesign scope**: the human widened it from three screens to every page, then asked whether fewer slices would be cheaper; chosen: five slices (21 shell and design system, 22 people, 23 dashboard, 24 compliance / email / sites, 25 portals) over seven, with every remaining screen prototyped in one pass (recommended).
- **No pagination**: first proposed for lists, then withdrawn once the business size (about 20 workers) was clear; the outbox keeps its existing server pagination (recommended).
- **Copy tone**: the human rejected explanatory "AI-sounding" helper lines in the prototypes; screens carry labels and data, not prose.
- **Form coverage**: the human asked whether every form needs a prototype; chosen: shared patterns plus boards only where the pattern does not cover the form (Edit profile, New candidate, result-after-action, file field, H&S upload with quiz, H&S assign), with a form-to-pattern table in `docs/design/README.md` (recommended).
- **Gate 1a decisions**: self-hosted Inter, remembered sidebar state, drawer below 1024 px, ESLint palette guard, inactive templates / documents neutral (all recommended).
- **Gate 1b**: the human asked for a component-based design so one change lands in one place; chosen: four layers (tokens in `index.css` → `components/ui` → `components/layout` → `features/hr/shared/status-badge.tsx`), Button variants renamed to the design's names, one slice despite ~130 production files, and a lint ban on raw file inputs (all recommended). AC-21.13 (shared `FileInput`) added at Gate 1b.
- **Gate 2**: approved without changes; inactive sites neutral, the AC-21.7 wording alignment and the changed test selectors accepted as presented.
- **Rule change**: `docs/rules/02-frontend-react.md` §3 rewritten to the new design system.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | tests (several) | AC IDs missing from test titles; no test for AC-21.2 and AC-21.10 | fixed (IDs prefixed; `e2e/shell.spec.ts` keyboard / focus-ring / same-origin font checks; AC-21.1 guarded by the lint rule) |
| should-fix | `features/hr/sites/deactivate-site-dialog.tsx` | AC-21.8 danger variant untested | fixed (`sites-page.test.tsx`) |
| should-fix | `contracts/contract-row.tsx`, outbox, versions, documents, assignments | row actions primary / secondary, breaking "one primary per area" | fixed (all row actions `ghost`) |
| must-fix | `components/layout/user-panel.tsx` | collapsed rail hid the 401 "Sign in again" recovery | fixed (icon link + test) |
| nit | candidate / employee detail pages | breadcrumb differed from other detail pages | fixed (`[List, name]`; selector change listed at Gate 2) |
| nit | 7 pages | copied loading paragraph | fixed (`components/ui/loading.tsx`) |
| nit | `email-outbox/email-outbox-page.tsx` | unchecked status cast | fixed (typed `find`) |
| nit | `components/ui/file-input.tsx` | caller `aria-describedby` dropped, hint not tied | fixed (merged ids + tests); every upload validator checks the type |
| nit | `components/layout/app-shell.test.tsx` | storage mock restored in the test body | fixed (`afterEach`) |
| nit | `frontend/eslint.config.js` | `type={'file'}` and arbitrary colours (`bg-[#...]`) slipped through | fixed |
| nit | slice doc AC-21.7 | wording said "page header", design says slim bar | fixed (wording aligned; flagged at Gate 2) |

Found by the Main Session at gate 3, not by the audit: the main chunk grew from 456 KB to 532 KB (Vite 500 kB warning) because the shell imported Radix Tooltip / floating-ui and the dialog stack eagerly. Fixed at the root: CSS-only rail tips (`rail-tip.tsx`, `Tooltip` deleted) and a lazily loaded mobile drawer; main chunk 458 KB, no warning.

Found at gate 4: two E2E specs clicked `getByRole('navigation').getByRole('link', { name: 'Employees' })`, which became ambiguous once the employee pages got a breadcrumb `nav`. Fixed by naming the sidebar (`{ name: 'Main' }`) in every E2E sidebar click (14 files); the three portal "no navigation" checks stay unscoped. Rerun: 27 passed.

## 3. Drift & Tech Debt Watch

- The portals (`features/hr/portal`, `features/hr/hs-portal`, `shared/portal-states.tsx`) still use palette classes, a raw file input and `selectClass`; exempt from the lint rule until slice 25, which must remove the exemptions.
- The lint rule was added inside a feature slice, not on its own branch (`03-verification.md` §7.5); the human approved it at Gate 1a (decision 4). Baseline 520 palette classes in 112 files → 0 outside the portals.
- Inactive sites changed from red to neutral (same reasoning as ★ templates / documents); added to the tone table in Phase 3 and flagged at Gate 2.
- Sheet and dialog animations never ran before (shadcn's `data-checked:` / `data-open:` variants did not match Radix's `data-state`); now they do. Watch E2E timing around dialogs.
- Dropped files bypass the picker's `accept`; safe only because every upload validator and the server check the type. A new upload must keep a validator.
- E2E specs must scope navigation queries by name (`Main`, `Breadcrumb`, `Status filter`): a page can now hold several `nav` landmarks.
- Revisit when slice 22-24 layouts land: `Card` / `PageHeader` props were sized for today's layouts; extend them there rather than restyling per page.

## 4. Time & Token Usage

- **Agent time**: 1:54 = active 0:58 + waiting on background work 0:57 (the session also covered the prototype work before Phase 1).

```text
Session bc2b98a4-7585-4db2-b3b5-2a6e9cff4af4  2026-12-12 09:28Z → 2026-12-12 13:31Z (wall 4 h 3 min)
  Branches: main, feat/21-design-system-and-shell
  Models: claude-opus-5-5
  Active 57 min 38 s | 214 requests | 220 tool calls | output 288,618 | fresh input 574,658 | cache read 42,886,185
  Wall split: active 57 min 38 s | waiting on the human 2 h 8 min | waiting on background work 56 min 43 s
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `frontend-dev` | sonnet | run 1: foundations | 20 min 45 s | 168,761 | 70 |
| `frontend-dev` | sonnet | run 2a: people pages | 7 min 11 s | 121,098 | 41 |
| `frontend-dev` | sonnet | run 2b: other pages | 7 min 35 s | 138,918 | 35 |
| `frontend-dev` | sonnet | run 3: lint guard | 1 min 53 s | 29,147 | 7 |
| `code-auditor` | opus | audit | 4 min 22 s | 112,486 | 46 |
| `frontend-dev` | sonnet | audit fixes | 16 min 16 s | 98,450 | 48 |
| `frontend-dev` | sonnet | bundle-size fix | 1 min 51 s | 34,537 | 9 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 44 | +630 / −66 |
| docs | 45 | +4024 / −22 |
| production | 133 | +2435 / −1691 |

Hand-written production files: 133 (+2435 / −1691)
```
