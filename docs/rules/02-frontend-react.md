# Frontend Engineering Rules (React 19)

## 1. Locked Tech Stack
- **Framework**: React 19 + TypeScript 5.7+ (`strict: true`) + Vite.
- **UI & Styling**: Tailwind CSS v4 + Shadcn/UI (`src/components/ui`).
- **Server State**: TanStack Query v5.
- **Routing**: TanStack Router (type-safe routing).
- **Forms & Validation**: React Hook Form + Zod.
- **Auth Client**: `oidc-client-ts` (integrating with backend OpenIddict via OAuth2 + PKCE).

## 2. Contract-First Workflow
1. Whenever backend endpoints or DTOs change, run `npm run generate-api` (runs `openapi-typescript` against the backend OpenAPI spec).
2. Generated types live in `src/api/schema.d.ts` — **NEVER edit this file manually**.
3. Organize UI features under `src/features/[module-name]/` mirroring backend modules.
