# Approved Plan: Repository Scaffolding + Slice 01 (Auth, Sites, Storage)

Status: APPROVED by human on 2026-12-02. Do not ask open questions; apply the decisions below.

## Review cycles

Work is delivered in four review cycles. **Implement ONLY the cycle marked CURRENT.**

1. Cycle 1 — Scaffolding, Compose, Caddy, CI  ✔ DONE (approved 2026-12-02, merged to `main`)
2. Cycle 2 — Auth: OpenIddict, login page, seeding, 401/403 tests  ✔ DONE (approved 2026-12-02, merged to `main`; Playwright E2E, Vitest unit tests and Sonar IDE binding added in the same cycle)
3. Cycle 3 — Storage, `Document`, `DocumentType`  ✔ DONE (approved 2026-12-02, merged to `main` as 1e37735)
4. **Cycle 4 — Site CRUD backend, then Sites UI**  ✔ DONE (approved 2026-12-03, merged to `main`; see "Notes from cycle 4")

**All four cycles are done: this plan is complete** and archived as `docs/plans/2026-12-03-slice-01-auth-sites-storage.md`. There is no CURRENT cycle; the next work (Slice 02) starts with a new Phase 1 plan that replaces this file.

When cycle 4 is approved and merged, archive this file to `docs/plans/YYYY-MM-DD-slice-01-auth-sites-storage.md` and commit it (AGENTS.md section 7, step 7).

Every turn: append the human's prompt and a ≤3-sentence response summary to `docs/interaction-log/YYYY-MM-DD.md` (AGENTS.md section 7, step 9); commit it with the next code commit.

## Fixed decisions

- Login UI: one server-rendered Razor Page `/account/login` inside `CoreSuite.Api`.
- Deploy: CI builds `api` and `web` images, pushes to GHCR, VPS pulls.
- Document upload/download HTTP endpoints are deferred to Slice 02. Slice 01 verifies storage through the service.
- **Site name is unique** (case-insensitive unique index on `lower(name)`); duplicate create/rename returns `409` ProblemDetails.
- `Site.IsActive` is a boolean flag changed via `Site.Activate()` / `Site.Deactivate()`; no Stateless machine.
- `Stateless` and `CsCheck` are NOT installed in Slice 01.
- Approved packages only (section "Packages"). Never add others.

## Repository layout

```text
.
├── backend/
│   ├── CoreSuite.slnx
│   ├── Directory.Build.props        # net10.0, LangVersion 14, Nullable enable, TreatWarningsAsErrors true, ImplicitUsings
│   ├── Directory.Packages.props     # central package management (ManagePackageVersionsCentrally)
│   ├── global.json                  # pin SDK 10.0.x (rollForward latestFeature) — machine also has SDK 11 installed
│   ├── src/
│   │   ├── CoreSuite.Api/           # Program, OpenIddict, login page, error handling, OpenAPI export, Dockerfile
│   │   ├── CoreSuite.SharedKernel/  # AuditableEntity, Result<T>, ICurrentUser, audit interceptor, IFileStorageService
│   │   └── Modules/
│   │       ├── CoreSuite.Modules.Identity/   # users, roles, OpenIddict stores, admin seeding
│   │       └── CoreSuite.Modules.Hr/         # Site, Document, DocumentType, Features/
│   └── tests/
│       ├── CoreSuite.UnitTests/
│       └── CoreSuite.IntegrationTests/
├── frontend/                        # React 19 + Vite; src/api, src/auth, src/routes, src/features/hr/sites
├── docker-compose.yml
├── Caddyfile
├── .env.example
└── .github/workflows/ci-cd.yml
```

## Runtime topology

Three containers: `postgres` (postgres:16-alpine, volume `pgdata`), `api` (port 8080 internal; volumes `storage:/app/storage`, `keys:/app/keys`), `web` (Caddy with built frontend baked in; ports 80/443).

- Caddy routes `/api/*`, `/connect/*`, `/account/*`, `/.well-known/*` to `api:8080`; everything else serves the SPA with `index.html` fallback.
- Same origin in production (no CORS). In dev the Vite proxy forwards the same four path prefixes to `http://localhost:5080`.
- API dev URL: `http://localhost:5080`. Vite dev URL: `http://localhost:5173`.
- API applies EF migrations for both DbContexts at startup (from cycle 2).
- OpenIddict signing/encryption certs and Data Protection keys persist in `/app/keys`, generated on first boot; Development uses OpenIddict dev certificates.

## Cycle 4 scope (CURRENT)

Branch: `feat/slice-01-cycle-4`. This is the last cycle of the plan. Read "Notes carried over from cycle 2", "Notes carried over from cycle 3", "Database schema" (`sites`), "Site API (cycle 4)", "Frontend (cycles 2 and 4)" and "Tests" below; they are the specification.

### Backend (backend-dev) — first
- `Site` entity in `CoreSuite.Modules.Hr` inheriting `AuditableEntity`: `name` varchar(200), `address` varchar(500), `is_active` bool default true. State changes only through `Site.Activate()` / `Site.Deactivate()` (no Stateless machine); rename/update through an entity method with invariants (name required, length limits).
- Second `hr` migration adding `sites` with a case-insensitive unique index on `lower(name)`. Explicit snake_case configuration like `Documents/DocumentConfiguration.cs`.
- The five endpoints in "Site API (cycle 4)": one slice per endpoint under `Modules.Hr/Features/Sites/<Name>/` behind a thin `SitesController : AdminControllerBase`. FluentValidation for requests; RFC 7807 errors (400 validation, 404 unknown id, 409 duplicate name on create and rename, including a unique-index race).
- Regenerate and commit `backend/src/CoreSuite.Api/openapi.json`.
- Tests: integration tests 1-5 against the real `/api/admin/sites` (reuse `ApiFactory` and `OAuthFlow`; if tests 1-2 already exist against a placeholder route, point them at the real one without weakening assertions); unit tests for `Site` methods and invariants.
- Gates: `dotnet build backend/CoreSuite.slnx -warnaserror`, `dotnet test backend/CoreSuite.slnx`; new-code coverage at or above 80%.

### Frontend (frontend-dev) — after the backend gates pass
- Regenerate `frontend/src/api/schema.d.ts` from `openapi.json`; never hand-write payload types.
- Replace the `/sites` placeholder route: Shadcn `DataTable` on `@tanstack/react-table`, "show inactive" toggle, status badges, create/edit in a `Sheet` (RHF + Zod), activate/deactivate, 409 duplicate-name shown as a field error, timestamps in `Pacific/Auckland`. Follow `docs/rules/02-frontend-react.md` section 3.
- Add the header primary-action slot to `components/layout/app-shell.tsx` and put the Sites "create" button in it.
- Colocated Vitest `*.test.ts(x)` for the new code (frontend new-code coverage at or above 80%).
- `frontend/e2e/sites.spec.ts`: create, edit, deactivate, "show inactive", using uniquely named sites.
- Gates: `npm run type-check && npm run test && npm run build`.

### Main session
- `code-auditor`, then gate 4 (this cycle changes a user-facing flow): `docker compose -p coresuite-e2e up -d --build` with a compliant `ADMIN_PASSWORD` in the shell, `npm run e2e`, `down -v`. Ports 80/443 must be free.
- Human Gate 2, then commit, merge, push, watch the pipeline.
- After the merge is approved: archive this file to `docs/plans/YYYY-MM-DD-slice-01-auth-sites-storage.md` and commit it with the final merge.

## Packages (approved; latest stable compatible with .NET 10 / React 19)

- Backend: `OpenIddict.AspNetCore`, `OpenIddict.EntityFrameworkCore`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design`, `FluentValidation`, `Microsoft.AspNetCore.OpenApi`, `Microsoft.Extensions.ApiDescription.Server`.
- Backend tests: `xunit`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.PostgreSql`.
- Frontend: `react`, `react-dom`, `vite`, `@vitejs/plugin-react`, `typescript`, `@types/react`, `@types/react-dom`, `@types/node`, `tailwindcss`, `@tailwindcss/vite`, shadcn/ui and its dependencies, `@tanstack/react-query`, `@tanstack/react-router`, `@tanstack/router-plugin`, `react-hook-form`, `@hookform/resolvers`, `zod`, `oidc-client-ts`, `openapi-typescript`, `openapi-fetch`, `@playwright/test`, `vitest`, `@vitest/coverage-v8`, `@testing-library/react`, `jsdom` (all approved by the human 2026-12-02).
- Only reference a package in a project when the current cycle uses it.

## Later cycles (reference only — do not implement until marked CURRENT)

### Database schema

`identity` schema (`IdentityDbContext`): ASP.NET Core Identity tables with `Guid` keys + the four OpenIddict tables. Own migrations history table.

`hr` schema (`HrDbContext`), own migrations history table:

```text
sites: id uuid PK, name varchar(200) (unique on lower(name)), address varchar(500), is_active bool default true, audit columns
document_types: id smallint PK, code varchar(50) UNIQUE, name varchar(100)
documents: id uuid PK, document_type_id smallint FK, original_file_name varchar(255), content_type varchar(100),
           size_bytes bigint, storage_key varchar(300) UNIQUE, audit columns
```

- Audit columns: `created_at`, `updated_at` (`timestamptz` UTC), `created_by`, `updated_by` (token `sub`), set by a SaveChanges interceptor.
- `document_types` seed via migration: `CandidateDocs`, `IdDocs`, `EmploymentContracts`, `SignedContracts`, `HsDocs`, `Qualifications`, `Other`.
- No document owner FKs yet (added by later slices).

### Notes carried over from the cycle 1 audit (apply in cycle 2)
- The build-time OpenAPI export boots the app, so startup migrations and admin seeding must be skipped during document generation (and must not require a database at build time).
- The API runs behind Caddy TLS: enable forwarded headers so the OpenIddict issuer and redirect URIs use `https://<DOMAIN>`.
- `docker-compose.yml` already passes `ConnectionStrings__Default`, `App__PublicUrl`, `ADMIN_EMAIL`, `ADMIN_PASSWORD` to the api container; use exactly these names.
- `frontend/src/api/schema.d.ts`, `frontend/src/routeTree.gen.ts` and `backend/src/CoreSuite.Api/openapi.json` are committed generated files; regenerate and commit them whenever endpoints or routes change.
- shadcn CLI adds the `cn` package (kept) and tries to add `@fontsource-variable/geist` (removed, not approved); `shadcn` itself belongs in devDependencies.

### Pipeline state as of 2026-12-02 (after cycle 1 merge to `main`)
- Workflow per AGENTS.md Phase 4: one feature branch per cycle (`feat/slice-01-cycle-2` next), merge to `main` after Human Gate 2 approval, push, then watch the run with `gh run watch`.
- `backend`, `frontend`, `sonar` jobs pass; images push to `ghcr.io/chriswu365/human-resource-management/{api,web}`.
- Last run on `main` (069dae4, 2026-12-02): `backend`, `frontend`, `e2e`, `sonar` all pass (quality gate green).
- Run 46866687081 on `main` (1e37735, cycle 3 merge): `backend`, `frontend`, `e2e`, `sonar` and `deploy` all pass. This is the first successful deploy: the human provisioned the VPS (deploy user `azureuser`). The next bullet is history.
- Production (confirmed reachable by the human 2026-12-03): Azure VM, `https://coresuite-hr.eastus.cloudapp.azure.com`, Let's Encrypt certificate via Caddy. Secrets live only in `/home/azureuser/coresuite/.env` on the VM (not in GitHub secrets). The site answers only on that host name, never on the bare IP.
- (Before the VPS was provisioned) `deploy` stopped at its preflight check ("VPS is not provisioned"): the VPS has no Docker. The human must run `deploy/bootstrap-vps.sh <deploy-user>` as root on the server once and edit `~/coresuite/.env`. Decision 2026-12-02: CI never installs software on the server.
- SonarCloud conventions learned in cycle 1: pin third-party GitHub Actions to full commit SHAs; `npm ci --ignore-scripts`; `await app.RunAsync()`; no `public partial class Program` (ASP0027, `WebApplicationFactory<Program>` works without it); shell scripts use `[[ ]]` and `curl --proto '=https' --tlsv1.2`.
- Frontend coverage: the gate failed on it after cycle 2 (new-code coverage 74.4% < 80%). Decision 2026-12-02: the human chose Vitest unit tests over a coverage exclusion. Every frontend cycle writes colocated `*.test.ts(x)` and runs `npm run test`; the `sonar` job feeds `frontend/coverage/lcov.info` to SonarCloud.
- More Sonar conventions learned in cycle 2: never call `npx <tool>` in CI (use `./node_modules/.bin/<tool>`); no `autofocus` attribute; a function must not return the same value on every path (S3516).
- The sonar job has an "Explain quality gate failure" step that prints failed conditions, issues and hotspots; read it with `gh run view <id> --log-failed`. The SonarCloud project is private (anonymous API calls fail).

### Notes carried over from cycle 2 (apply in cycles 3 and 4)
- Admin controllers inherit `AdminControllerBase` (SharedKernel; route `api/admin/[controller]` + `Admin` policy on the bearer scheme). `ICurrentUser` (SharedKernel) gives the token `sub`; use it for audit columns.
- Integration tests share `ApiFactory` (Testcontainers Postgres) and `OAuthFlow` (login + PKCE helper that returns a bearer token) in `CoreSuite.IntegrationTests`; reuse them, do not create another factory. Startup needs a database, so every test host goes through `ApiFactory`.
- `AuthSetup.IsOpenApiBuild` guards everything that must not run during the build-time OpenAPI export (migrations, seeding, key files). `HrDbContext` migrations at startup must sit behind the same guard.
- `IdentityDbContext` uses `IdentityUser<Guid>` / `IdentityRole<Guid>` directly, schema `identity`. The migration was scaffolded with `dotnet-ef` 10.0.15 installed to a temp tool path (not global, not in the repo); do the same for `HrDbContext`.
- `ADMIN_PASSWORD` must satisfy the Identity default policy (6+ chars, upper, lower, digit, symbol); the API refuses to start with `change-me`. The human's local `.env` still has `change-me`: for a local stack pass a compliant `ADMIN_PASSWORD` in the shell, and use an isolated project (`docker compose -p coresuite-smoke up -d --build`, then `down -v`).
- Production fails fast when `ADMIN_EMAIL`, `ADMIN_PASSWORD` or `App:PublicUrl` is missing. Forwarded headers trust proto + host from any proxy: the api service must never publish a port.
- Access tokens are encrypted (opaque to the SPA). Post-logout redirect URI is `<origin>/` with the trailing slash.
- Frontend: `src/auth/userManager.ts`, root-route guard in `routes/__root.tsx`, bearer + one-shot 401 guard in `src/api/client.ts`, shell in `components/layout/app-shell.tsx`. The header has no primary-action slot yet: add it in cycle 4 with the Sites "create" button (rule file section 3). `/sites` is a placeholder route to replace.
- Playwright E2E added 2026-12-02 at the human's request: specs in `frontend/e2e/` (`auth.spec.ts` covers redirect to login, wrong password, sign in + shell + sign out), `npm run e2e` against the Compose stack with `ADMIN_EMAIL` / `ADMIN_PASSWORD` in the environment, CI job `e2e` (deploy waits for it). Rules: `docs/rules/03-verification.md` section 4 and AGENTS.md section 5 gate 4. **Cycle 4 must add `frontend/e2e/sites.spec.ts`** (create, edit, deactivate, "show inactive"), using uniquely named sites.
- Local Sonar is IDE-only (SonarQube for IDE, connected mode bound in `.vscode/settings.json`); no local scanner, no pre-commit hook. CI stays the authority.
- Vite proxy must keep `changeOrigin: false` (the issuer follows the Host header).
- This machine reserves TCP 5041-5140 and 5153-5252 (Windows excluded port ranges), so the API on 5080 and Vite on 5173 cannot bind locally; verify through the Compose stack at `https://localhost` instead.
- Audit nits accepted, not fixed: `GET /connect/logout` without `id_token_hint` still clears the session (forced re-login only); no test triggers lockout; the 401 guard and the React UI were never exercised in a browser (smoke test used curl).
- Harmless log noise in the api container: one failed `__EFMigrationsHistory` query on first boot, and `libgssapi_krb5.so.2` not found (Npgsql probing Kerberos).

### Notes carried over from cycle 3 (apply in cycle 4 and Slice 02)
- `HrDbContext` (`CoreSuite.Modules.Hr`, schema `hr`, history table `hr.__EFMigrationsHistory`) exists with `Documents` and `DocumentTypes`; migration `InitialHr`. Cycle 4 adds `Site` to this context with a second migration (scaffold with `dotnet-ef` 10.0.15 from a temp tool path; one is still at `%TEMP%\coresuite-ef-tools`). Entity mappings are explicit snake_case configurations under the feature folder (`Documents/DocumentConfiguration.cs`); follow the same pattern for `Site`.
- `AuditableEntity` + `AuditInterceptor` (SharedKernel, scoped, registered on `HrDbContext`): inherit `AuditableEntity` and the four audit columns are stamped automatically. With no current user (startup, seeding) the `*_by` columns stay `NULL`. `created_at` / `created_by` are write-once: the interceptor restores them on update.
- SharedKernel references `Npgsql.EntityFrameworkCore.PostgreSQL` only to get EF Core types for the interceptor (`Microsoft.EntityFrameworkCore` alone is not on the approved list). Accepted by the audit as a nit.
- Storage root config key: `App:StoragePath` (env `App__StoragePath`), default `storage` relative to the content root = `/app/storage` in the container; Compose and the Dockerfile needed no change. `ApiFactory` points it at a temp directory and deletes it on dispose.
- `LocalFileStorageService` ignores `fileName` / `contentType` (kept in `Document` metadata only). A failed or cancelled upload deletes its partial file. Bad keys throw `ArgumentException`.
- For the Slice 02 download endpoint: `GetStreamAsync` throws `FileNotFoundException` for a missing file, `DirectoryNotFoundException` for a missing month directory and `UnauthorizedAccessException` for a key naming a directory; map all three to 404. Upload then DB-save is not atomic: if saving the `Document` row fails, the endpoint must call `DeleteAsync`.
- `DocumentType` ids are fixed 1–7 in the plan's order; display names were chosen by the implementer (e.g. `HsDocs` = "Health and safety documents"). FK `documents.document_type_id` is `ON DELETE RESTRICT`.
- Audit nits accepted, not fixed: a storage root of `/` or `C:\` rejects every key (fail-closed); symlinks under the root are not resolved; one test calls synchronous `SaveChanges()` on purpose to cover the sync interceptor path (Sonar may flag it as a smell).
- Test counts after cycle 3: 32 unit, 27 integration, 31 Vitest.

### Notes from cycle 4 (apply in Slice 02)
- Gate results 2026-12-03: backend build 0 warnings; 49 unit, 46 integration, 56 Vitest (frontend coverage 100% lines, 98.3% branches); Playwright 4/4 against the `coresuite-e2e` stack; `code-auditor` verdict PASS WITH NITS, no must-fix.
- Request validation: `FluentValidation` 12.2.0 runs through `ValidateRequestAttribute` (SharedKernel) on `AdminControllerBase`; validators and handlers are registered by hand in `AddHrModule` (`FluentValidation.AspNetCore` / DI extensions are not approved). `Program.cs` sets `SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true`, so **every new request DTO needs a registered validator** (there is no implicit required check any more); Razor Pages need explicit `[Required]`.
- Error contract: 400 and 409 are both `ValidationProblemDetails` with camelCase `errors` keys (`errors.name[0]`); 404 is plain `ProblemDetails`. The frontend maps `errors.<field>[0]` to RHF `setError` (`features/hr/sites/sites-api.ts`, `SiteApiError.fieldErrors`). `openapi.json` has no `operationId`s: address operations by path + method.
- `sites` unique index `ix_sites_name_lower` is hand-written SQL in migration `AddSites` (EF cannot model an expression index; it is not in the snapshot). Duplicate handling = pre-check + catch of that constraint's unique violation (`SiteRules.cs`). Reuse the pattern for other case-insensitive unique names.
- Site behaviour chosen by the implementer: name/address trimmed; address optional (stored as empty string); inactive sites keep their name reserved; list ordered by name; activation idempotent; ids from `Guid.CreateVersion7()`.
- Frontend: header primary action = `<HeaderAction>` (context + portal in `components/layout/app-shell.tsx`). `@tanstack/react-table` is **v9** (`useTable`, not the v8 `useReactTable` from the shadcn docs). Search is a plain `useMemo` filter in the page. Unused shadcn exports (`SheetTrigger`, `SheetClose`, `TableFooter`, `TableCaption`) were removed for coverage; `shadcn add --overwrite` brings them back. Test helpers: `mockSignedInApi()` in `src/test/render-app.tsx`, fixtures in `src/test/sites.tsx`.
- Tests on the removed `/sites` placeholder text were re-pointed to `heading "Sites"` / the "No active sites" empty state (audit: equal strength, not weakened).
- Accepted deviations / audit nits, not fixed: OpenAPI marks `address` required although the server accepts it missing (N1); "Show inactive" switch instead of status filter pills, as the plan specifies (N2); no test for a literal `null` JSON body (N3); `SitesController.ToActionResult` maps any non-NotFound failure to 409 (N4, revisit when a third error appears); validation key camel-casing handles only the first segment (N5); list order follows DB collation (N6); the status-change error banner lingers until the next mutation (N7).
- Local E2E recipe that worked: `DOMAIN=localhost ADMIN_EMAIL=admin@example.com ADMIN_PASSWORD=<compliant>` in the shell for both `docker compose -p coresuite-e2e up -d --build` and `npm run e2e`, then `down -v`.

### Auth (cycle 2)
- Authorization Code + PKCE, refresh tokens (`offline_access`).
- Endpoints: `/connect/authorize`, `/connect/token`, `/connect/logout`, `/.well-known/openid-configuration`.
- Client seed: public client `coresuite-spa`, PKCE required, redirect URIs from config, scopes `openid profile roles offline_access`.
- Admin seed: idempotently create `Admin` role and a user from `ADMIN_EMAIL` / `ADMIN_PASSWORD`; fail fast in Production if missing.
- OpenIddict validation against local server. Policy `Admin` = authenticated + role `Admin`, applied to all `/api/admin/*` controllers via shared base route + policy.
- Lifetimes: access token 1 hour, refresh token 14 days.

### Storage (cycle 3)

```csharp
public interface IFileStorageService
{
    Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken ct); // returns storageKey
    Task<Stream> GetStreamAsync(string storageKey, CancellationToken ct);
    Task DeleteAsync(string storageKey, CancellationToken ct);
}
```

`LocalFileStorageService` under a configured root (`/app/storage`). Server-generated key `yyyy/MM/{guid}`; never use the user's file name in a path; resolved paths must stay inside the root. No static serving.

### Site API (cycle 4) — all require `Admin`; errors are RFC 7807 (400 validation, 404 not found, 409 duplicate name)

| Method | Route | Request | Response |
|---|---|---|---|
| GET | `/api/admin/sites?includeInactive=false` | — | `200 SiteResponse[]` |
| GET | `/api/admin/sites/{id}` | — | `200 SiteResponse` |
| POST | `/api/admin/sites` | `{ name, address }` | `201 SiteResponse` |
| PUT | `/api/admin/sites/{id}` | `{ name, address }` | `200 SiteResponse` |
| PUT | `/api/admin/sites/{id}/active` | `{ isActive }` | `200 SiteResponse` |

`SiteResponse` = `{ id, name, address, isActive, createdAt, updatedAt }`. One slice per endpoint under `Modules.Hr/Features/Sites/<Name>/` behind a thin `SitesController`.

### Frontend (cycles 2 and 4)
- Routes: `/` (redirect to `/sites`), `/auth/callback`, `/sites`.
- `oidc-client-ts` `UserManager`, auth guard on root route, bearer token attached in API client.
- Sites UI: table with "show inactive" toggle, create/edit form (RHF + Zod), activate/deactivate. Timestamps shown in `Pacific/Auckland`.
- The human added section 3 "UI/UX & Visual Design System" to `docs/rules/02-frontend-react.md` on 2026-12-02 (after plan approval). It governs all UI from cycle 2 on: layout shell (sidebar + sticky header), palette, status badges, Shadcn `DataTable` on `@tanstack/react-table` for lists, `Sheet` for quick-edit forms (so the Site create/edit form is a Sheet, not a dialog), `lucide-react` icons only. `@tanstack/react-table` is approved by that rule.

### Tests
Integration (xUnit + Testcontainers.PostgreSql + WebApplicationFactory):
1. Unauthenticated `/api/admin/sites` → 401.
2. Token for user without `Admin` role → 403.
3. Full flow: login page → authorize with PKCE → token exchange → create, update, deactivate Site.
4. Deactivated sites hidden by default, shown with `includeInactive=true`.
5. Validation: empty name → 400; unknown id → 404; duplicate name (case-insensitive) → 409.
6. Admin seeding idempotent across restarts.
7. Seven `DocumentType` rows exist.
8. `IFileStorageService`: upload, save `Document` metadata, read stream back byte-identical, delete.

Unit: `Site` entity methods and invariants; storage key generation and path-traversal rejection.
