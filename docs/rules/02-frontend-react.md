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

## 3. UI/UX & Visual Design System (Modern B2B SaaS Style)
Follow a clean, high-density, low-noise enterprise aesthetic (inspired by Linear & Vercel Dashboard):
- **Layout Shell**:
  - Fixed left sidebar (`w-64`, subtle border-r) with grouped navigation (`Dashboard`, `Candidates`, `Employees`, `Contracts`, `H&S documents`, `Sites`) and current user profile at the bottom.
  - Sticky top header (`h-14`) showing breadcrumb navigation and primary page action button on the right.
  - Main content area with `max-w-7xl mx-auto p-6` and generous whitespace (`gap-6`).
- **Color & Surface Palette**:
  - Light mode first: Page background `bg-slate-50/50`, cards `bg-white border border-slate-200/80 shadow-xs rounded-lg`.
  - Primary brand accent: Deep Slate / Indigo (`slate-900` for primary buttons, `indigo-600` for active links/highlights).
  - Semantic status badges (soft pill style `rounded-full px-2.5 py-0.5 text-xs font-medium`):
    - `Approved / Signed / Active / Acknowledged`: `bg-emerald-50 text-emerald-700 border-emerald-200`
    - `Pending / Sent / OnboardingInProgress`: `bg-amber-50 text-amber-700 border-amber-200`
    - `Rejected / Expired / Inactive`: `bg-rose-50 text-rose-700 border-rose-200`
    - `Draft`: `bg-slate-100 text-slate-600 border-slate-200`
- **Data Tables & Forms**:
  - Use Shadcn `DataTable` (`@tanstack/react-table`) for all lists with search filter, status filter pills, and clear empty states (icon + explanation + primary CTA button).
  - Forms inside clean `Sheet` (slide-over drawer) for quick edits or centered `max-w-2xl` cards for multi-section forms.
- **Icons**: Use `lucide-react` exclusively (`size-4` for buttons/nav, `size-5` for card headers).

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
- **Independent panels**: a page made of independent panels (the dashboard, `features/hr/dashboard/`) gives each panel its own query and its own loading / error + Retry / empty state (`DashboardPanel`), so one failing request never blanks the others; Retry refetches only that panel. List keys built from row values include the position when rows can repeat (audit rows written in the same instant).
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
