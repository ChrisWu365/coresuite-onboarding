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

## 3. UI/UX & Visual Design System (Modern B2B SaaS Style)
Follow a clean, high-density, low-noise enterprise aesthetic (inspired by Linear & Vercel Dashboard):
- **Layout Shell**:
  - Fixed left sidebar (`w-64`, subtle border-r) with grouped navigation (`Dashboard`, `Candidates`, `Employees`, `Contracts`, `H&S Docs`, `Sites`) and current user profile at the bottom.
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
