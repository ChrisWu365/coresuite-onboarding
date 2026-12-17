# Frontend Engineering Rules (React 19)

## 1. Locked Tech Stack
- **Framework**: React 19 + TypeScript 5.7+ (`strict: true`) + Vite.
- **UI & Styling**: Tailwind CSS v4 + Shadcn/UI (`src/components/ui`).
- **Server State**: TanStack Query v5.
- **Routing**: TanStack Router (type-safe routing).
- **Forms & Validation**: React Hook Form + Zod.
- **Auth Client**: `oidc-client-ts` (integrating with backend OpenIddict via OAuth2 + PKCE).
- **Unit Tests**: Vitest + `@testing-library/react` on `jsdom`, colocated as `*.test.ts(x)` next to the code. New frontend code must keep SonarCloud new-code coverage at or above 80%; mock `oidc-client-ts` and `fetch` with `vi.mock` / `vi.fn` (no extra mocking packages).
- **Browser E2E Tests**: `@playwright/test` in `frontend/e2e/` (see `docs/rules/03-verification.md` section 4). Every slice that adds a user-facing flow adds one happy-path spec for it.

## 2. Contract-First Workflow
1. Whenever backend endpoints or DTOs change, run `npm run generate-api` (runs `openapi-typescript` against the backend OpenAPI spec).
2. Generated types live in `src/api/schema.d.ts` — **NEVER edit this file manually**.
3. Organize UI features under `src/features/[module-name]/` mirroring backend modules.
4. `src/api/schema.d.ts`, `src/routeTree.gen.ts` and `backend/src/CoreSuite.Api/openapi.json` are committed generated files. CI regenerates them and fails if the committed copy differs, so commit the regenerated files with every contract or route change.

## 3. UI/UX & Visual Design System
The approved design is `docs/design/` (PRD §11): `README.md` holds the tokens, type scale, component rules and the map of every form to its pattern; `prototype/*.dc.html` are the screens (inline styles, read the markup for exact values). Calm B2B SaaS for daily HR admin work: warm-neutral page, white bordered cards, one indigo accent, status colours only for status.
- **Layers** (a change lands in one place): 1. tokens in `src/index.css` `@theme`, the only place a colour, radius or font value lives; 2. `src/components/ui/`: building blocks with no HR knowledge (`Button`, `Badge`, `Card`, `Alert`, `EmptyState`, `LoadError`, `Field`, `StatusTabs`, `FileInput`, `NativeSelect`, `Loading`, inputs, `Dialog`, `Sheet`, `Table`); 3. `src/components/layout/`: `AppShell`, `Sidebar` (CSS-only rail tips, drawer loaded on first open), `PageHeader`; 4. `src/features/hr/shared/status-badge.tsx`: the one map from every domain status to its label and tone. Pages compose these and never restyle them.
- **Colour**: use the token utilities (`bg-surface`, `text-muted-foreground`, `bg-success-soft`, ...), never a Tailwind palette class (`slate-`, `indigo-`, `rose-`, ...); ESLint fails on one under `src/features` and `src/components/layout` (the public portals until slice 25). A status is shown only through `StatusBadge`, always with its text label.
- **Shell**: sidebar with grouped navigation, collapsible to a 64 px icon rail (remembered per browser), a drawer below 1024 px. A user with several companies gets the company switcher under the brand row (its menu is a lazy chunk); a past-due company shows a warning banner above every page. No top bar: every page starts with `PageHeader` (title, optional breadcrumb and meta, actions on the right).
- **Typography** (Inter, self-hosted in `public/fonts`): page title 22/28 semibold, section heading 15/22 semibold, field value 14/20 medium, body 14/20, label and metadata 12/16 muted. Values outweigh their labels.
- **Buttons**: `primary` (one per page area), `secondary`, `ghost` (row actions), `danger` (destructive actions, which always confirm in a dialog).
- **Forms**: create and edit forms open in a `Sheet` from the right; more than six fields are grouped into titled sections; optional fields say "(optional)" in the label. One decision is a centred `Dialog`. An action that issues something shown only once turns its sheet or dialog into the result, with Done. Neither closes while saving. Every file upload uses `FileInput` (ESLint rejects a raw `<input type="file">` outside `components/ui`).
- **Lists**: plain tables in a `Card`, row name first, row actions as ghost buttons; status filters as `StatusTabs`; empty, loading and error states through `EmptyState` and `LoadError`. No pagination at the current size except the email outbox (PRD §11).
- **Icons**: `lucide-react` only (`size-4` in buttons and navigation).
- **Company of the page** (Slice 37): `TenantGate` picks the company once per page load, before any other request can run. Changing it is always a full page load (`switchTenant`), never a state change, because query keys carry no tenant and cached data would show under the wrong company. The API client reports a `403` `tenant_suspended` / `tenant_expired` to the gate, which replaces the app with the blocked page; no page handles these reasons itself.
- **Permissions on screens** (Slice 31): `useCan(...keys)` (`src/components/layout/use-can.ts`) reads the open company's permissions from `me`; never compare a role name. A page follows the read permission of its area in `src/components/layout/area-access.ts`: a new admin route gets its entry there, and without access the page never mounts. A card that shows another area's data is neither rendered nor requested without that area's `read`.
  - Gate the button that starts an action, never the dialog, form or alert that shows its result: after a refused action `me` is read again and the button disappears, so a message inside the `useCan` condition would vanish with it.
  - Withheld details (Slice 40): decide from the record's `withheld` list (`features/hr/shared/withheld.tsx`), never from a null value, which also means "not provided". Who may download which file is decided only in `features/hr/shared/file-access.tsx`.

## 4. Code Organisation & Shared Code
These rules exist because the same nits recurred across review cycles (cross-feature imports, lax date checks, missing load states, copied markup).
- **Feature boundaries**: a feature folder (`src/features/<module>/<feature>/`) never imports from a sibling feature folder. Enforced by ESLint (`eslint-plugin-boundaries` in `frontend/eslint.config.js`, run by `npm run lint` locally and in CI); fix a violation by moving the code, never with an `eslint-disable` comment or a rule exception.
  - Only `*-api.ts` files and `src/api/` import `@/api/client` (also enforced by ESLint); components and hooks call those API modules.
  - Code used by two or more features lives in `src/features/<module>/shared/` (UI helpers, formatters, validation rules) or `src/api/` (API errors, query keys, fetch helpers).
  - A workflow that spans two features (e.g. site assignments between employees and sites) gets its own feature folder. Its components take the data they need as props from the calling page instead of querying another feature's API.
  - Move shared code on its **second** user, not in anticipation of one (YAGNI).
- **Dates**: date-only input (`YYYY-MM-DD`) is validated with the shared ISO date rule in `features/hr/shared/iso-date.ts` (exact format and a real calendar date) and formatted with the shared formatter. Never use `Date.parse` or `new Date(string)` to validate a date-only value: it accepts `2026-02-30` and `2026-2-3`.
- **Server data states**: every component that renders API data handles loading, error (with a Retry action where the user can recover) and empty states explicitly, and each state has a test. A select fed by a query never fails silently.
- **Public pages**: token pages (`/apply/`, `/hs/`) are listed in `isPublicPath` (`routes/__root.tsx`) and share `PortalCard` / `PortalLoading` / `PortalFailed` (`features/hr/shared/portal-states.tsx`) and `tooManyAttemptsMessage`.
- **Generated numbers**: `schema.d.ts` types integer fields as `number | string`; convert with `Number()` before arithmetic or comparison.
- **Status filters**: a list filtered by status uses a `<nav aria-label="Status filter">` of `aria-pressed` buttons, with the status in the URL search (`validateSearch` typed from the generated enum, defaults dropped from the URL; `routes/email-outbox.tsx`).
- **jsdom limits**: do not drive hundreds of DOM interactions in a unit test to reach a limit (500 selected employees); test a pure helper (`exceedsLimit`) and use one bulk control.
- **Test-only helpers** for a feature live in `src/test/` (e.g. `src/test/offboarding.ts`); the boundaries rule rejects them inside the feature folder.
- **Independent queries**: a page built from several queries (the dashboard, `features/hr/dashboard/`: overview and recent activity) gives each query its own loading / error + Retry / empty state, so one failing request never blanks the rest; Retry refetches only that query. List keys built from row values include the position when rows can repeat (audit rows written in the same instant).
- **Duplication**: the second copy of the same UI markup (badges, empty cells, table fragments) is extracted into a shared component.

## 5. API Errors & Retries
- Every feature error class (`EmployeeApiError`, `SiteApiError`, `CandidateApiError`, ...) extends `ApiFieldError` (`src/api/api-field-error.ts`), and every API function passes `response.status` as its second constructor argument. An `ApiFieldError` without a status is never retried.
- Decisions on errors use the HTTP `status` (and `fieldErrors` keys such as `status` / `reason`), never the message text.
- Query retries come from `shouldRetryQuery` (`src/api/query-retry.ts`, via `createQueryClient()` in `main.tsx`): only a 5xx or a network `TypeError`, at most twice. Never add a per-page or per-query `retry` override. Tests render with `retry: false` (`src/test/render-app.tsx`); to test the policy itself, build a client with `createQueryClient()`.
- Unexpected errors and unknown routes are handled by the router defaults in `src/components/layout/router-defaults.ts` (`RouteError` with Retry + Go home, `PageNotFound`), spread into the router in both `main.tsx` and `render-app.tsx`.
- Query keys used by more than one feature live in `src/api/query-keys.ts` (constants and factories such as `siteAssignmentsKey`), so an invalidation always hits the key the reader uses. An action that adds a document to an employee (contract upload, signed upload) also invalidates `employeeDetailKey`.
- The backend's 409 bodies carry no `code` field (a `ValidationProblem` with `errors.status` plus extensions). Recognise a specific 409 by its extension (`missingItems` → `ActivationBlockedError`, `src/api/employee-api-error.ts`); show other 409s from `errors.status`.
- A 409 on a lifecycle action means the status changed meanwhile: close the dialog, invalidate the employee queries (`employeesQueryKey`), and keep the message as a `role="alert"` in a parent that stays mounted (`offboarding-actions.tsx`). 400 / 404 / other errors stay in the dialog.
- A non-field server error the form should show (for example a 502 `detail`) is mapped into an `ApiFieldError` under `status`, so the shared form error renders it (`sendContract`).
