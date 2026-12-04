# Slice 01: AuthN/AuthZ, Site Management & File Storage Foundation

## Goal
Establish the foundational authentication system, shared file storage service, and Site master data management.

## Scope
1. **OpenIddict AuthN/AuthZ**:
   - Configure OpenIddict in `CoreSuite.Api` (Authorization Code Flow + PKCE, backed by PostgreSQL).
   - Seed an initial `Admin` role and default administrator account via environment variables.
   - Protect all `/api/admin/*` routes with `Admin` authorization policy.
2. **File Storage & DocumentType Seed**:
   - Implement `IFileStorageService` (`UploadAsync`, `GetStreamAsync`, `DeleteAsync`) backed by local Docker volume storage (`/app/storage`).
   - Create `Document` and `DocumentType` entities; seed initial document categories (Candidate Docs, ID Docs, Employment Contracts, Signed Contracts, H&S Docs, Qualifications, Other).
3. **Site Master Data (CRUD)**:
   - Create `Site` entity (`Id`, `Name`, `Address`, `IsActive`, `AuditableEntity` fields).
   - Endpoints & UI: List sites, create site, update site details, and toggle `IsActive` status.

## Key Verification Requirements
- **Security Test**: Unauthenticated requests to `/api/admin/*` return `401`; non-admin tokens return `403`.
- **Integration Test (Testcontainers)**: Full OAuth2 login -> token exchange -> create/update/deactivate Site -> file upload and stream retrieval via `IFileStorageService`.
- **Browser E2E Test (Playwright, against the Compose stack)**: an unauthenticated visitor is redirected to the login page; a wrong password is rejected; the admin signs in, sees the layout shell with their identity, and signs out. Once the Sites UI exists: create a site, edit it, deactivate it, and see it only with "show inactive".

## Acceptance Criteria

Status: **CONFIRMED** (as implemented; reverse-engineered from the code and tests and confirmed by the human on 2026-12-04). Medium gaps are scheduled into the robustness cycle; Low gaps are deferred, neither scheduled nor accepted. Evidence in brackets: integration tests in `CoreSuite.IntegrationTests`, unit tests in `CoreSuite.UnitTests`, Vitest files, E2E specs in `frontend/e2e/`.

### Auth
- **AC-01.1** Given no token, When calling any `/api/admin/*` endpoint, Then `401`. [`AdminAuthorizationTests.Unauthenticated_request_returns_401`]
- **AC-01.2** Given a malformed or invalid bearer token, Then `401`. [`AdminAuthorizationTests.Invalid_bearer_token_returns_401`]
- **AC-01.3** Given only an Identity login cookie (no bearer token), Then the API does not authorize: the policy is pinned to the OpenIddict bearer scheme. [`AdminAuthorizationTests.Login_cookie_alone_does_not_authorize_the_api`]
- **AC-01.4** Given a valid token for a user without the `Admin` role, Then `403`. [`AdminAuthorizationTests.Token_for_user_without_admin_role_returns_403`]
- **AC-01.5** Given the seeded admin, When signing in with Authorization Code + PKCE (public client `coresuite-spa`, scopes profile / roles / offline_access), Then a token is issued and `/api/admin/me` returns email and roles. [`AdminAuthorizationTests.Admin_signs_in_with_pkce_and_reads_own_profile`]
- **AC-01.6** Given a refresh token (access 1 h, refresh 14 d), When redeemed, Then a new working access token is issued; the principal is rebuilt from the database and a user no longer allowed gets `invalid_grant`. [`AdminAuthorizationTests.Refresh_token_yields_a_new_working_access_token`; the `invalid_grant` path is untested]
- **AC-01.7** Given a wrong email or password, Then the login page shows "Invalid email or password." for every failure, including lockout. [`AdminAuthorizationTests.Wrong_password_redisplays_the_login_page_without_signing_in`, `auth.spec.ts`; lockout untested]
- **AC-01.8** Given a `ReturnUrl` to another site, When login succeeds, Then the redirect goes to `/`; a login POST without an antiforgery token is rejected. [`AdminAuthorizationTests.Login_never_redirects_to_another_site`, `.Login_form_without_antiforgery_token_is_rejected`]
- **AC-01.9** Given `ADMIN_EMAIL` / `ADMIN_PASSWORD`, When the app starts, Then the Admin role and user are created idempotently (an existing user is not reset); in Production missing credentials or `App:PublicUrl` abort startup and signing / encryption certificates persist in the keys directory. [`IdentitySeedingTests`]
- **AC-01.10** Given an unauthenticated visitor, Then the SPA redirects to the login page; after sign-in the admin lands on `/sites`, sees their email and role, and Sign out returns to the login page. [`auth.spec.ts`, `user-panel.test.tsx`, `callback.test.tsx`]
- **AC-01.11** Given the `/auth/callback` code exchange fails (reload, bookmark), Then "Sign-in could not be completed" with a "Sign in again" link. [`callback.test.tsx`]
- **AC-01.12** Given the user panel gets `401`, Then "Your session was rejected by the server." with "Sign in again"; a `403` shows the error text without retry. [`user-panel.test.tsx`]

### Sites (`/api/admin/sites`)
- **AC-01.13** Given a valid `{name, address}`, When POST, Then `201` with Location, a v7 id, `isActive = true`, trimmed values (missing address stored as ""), audit columns stamped. [`SitesApiTests.Admin_signs_in_then_creates_updates_and_deactivates_a_site`, `SiteTests`]
- **AC-01.14** Given an empty / whitespace name, name > 200 or address > 500, When creating or updating, Then `400` ProblemDetails keyed by camelCase field; values at the maximum are accepted. [`SitesValidationTests`]
- **AC-01.15** Given a name equal to another site's (ignoring case and surrounding spaces, inactive sites included), When creating or renaming, Then `409` on `name`; a site may keep its own name or change only its case; a concurrent double create yields one site (unique index `ix_sites_name_lower`). [`SitesValidationTests.Duplicate_name_*`, `.Concurrent_creates…`]
- **AC-01.16** Given an unknown id, When GET, PUT, PUT `/active` or GET `/assignments`, Then `404`. [`SitesValidationTests.Unknown_id_returns_404_on_every_route_that_takes_one`]
- **AC-01.17** Given PUT `/{id}/active` with `{isActive}`, Then the flag is set (idempotent, `200`); a missing or malformed flag gives `400`. [`SitesValidationTests.Missing_or_malformed_active_flag…`]
- **AC-01.18** Given the list, Then sites are sorted by name and inactive ones are hidden unless `includeInactive=true`. [`SitesApiTests.Deactivated_sites_are_hidden_by_default_and_shown_with_includeInactive`]
- **AC-01.19** Given GET `/{id}/assignments`, Then active assignments come first, then ended ones, each newest start first. [`SiteAssignmentsListTests`]
- **AC-01.20** Given the Sites page, Then it shows status badge, address and NZ update time, a "Show inactive" switch and client-side search; empty states "No active sites" / "No sites yet" / "No sites match your search."; a load error with Retry; a status-change failure message. [`sites-page.test.tsx`]
- **AC-01.21** Given the site form, Then it mirrors the server limits, maps server `400` / `409` onto fields, shows other errors as a root message, and Cancel discards. [`site-form-sheet.test.tsx`]
- **AC-01.22** Given an admin in the browser, Then they create, edit and deactivate a site and see it only with "Show inactive". [`sites.spec.ts`]

### Storage
- **AC-01.23** Given a stream, When `UploadAsync`, Then a server-generated key `yyyy/MM/{guid}` is returned (the file name never enters the path), content is AES-GCM encrypted bound to its key, and read-back is identical. [`LocalFileStorageServiceTests`, `EncryptedFileStorageTests`, `DocumentStorageTests`]
- **AC-01.24** Given a failed or cancelled upload, Then no partial file remains; deleting a missing file is a no-op. [`LocalFileStorageServiceTests`]
- **AC-01.25** Given a key with `../`, an absolute path or a sibling-prefix escape, Then `ArgumentException`. [`LocalFileStorageServiceTests.Keys_that_leave_the_root_are_rejected`]
- **AC-01.26** Given the migration, Then the seven document types are seeded; a document cannot share a storage key or reference an unknown type. [`DocumentStorageTests`]

### Robustness cycle (CONFIRMED by the human 2026-12-04; closes GAP-01.2, 01.4, 01.5, 01.7, 01.8, 01.14)
- **AC-01.27** Given any admin or public endpoint, When it fails because a resource does not exist, Then `404` ProblemDetails without `errors`; When a business rule conflicts, Then `409` ValidationProblemDetails with the message under `errors.<field>` (a named field such as `name`, `email`) or `errors.status`; When the entity rejects a value, Then `400` under `errors.<field>`. One shared mapping produces this shape for every controller.
- **AC-01.28** Given a `DomainException` that no handler catches, When the request runs, Then `409` ValidationProblemDetails under `errors.status` (not `500`), and nothing is saved.
- **AC-01.29** Given a render or loader error on any route, Then an error page with "Retry" and "Go home" is shown instead of a blank screen.
- **AC-01.30** Given an unknown URL inside the app, Then a "Page not found" page with a link home is shown.
- **AC-01.31** Given a query that fails with a `4xx`, Then it is not retried; a `5xx` or network failure is retried at most twice before the page shows its error state.
- **AC-01.32** Given an active site with N > 0 active assignments, When PUT `{id}/active` with `isActive: false` and without `endActiveAssignments: true`, Then `409` under `errors.status` with the extension `activeAssignmentCount: N`, and nothing changes.
- **AC-01.33** Given the same site, When PUT with `isActive: false, endActiveAssignments: true`, Then the site is inactive and each of its active assignments is ended (end date today in `Pacific/Auckland`, or its start date if that is later) with an audit row each, all in one transaction. A site with no active assignments deactivates without the flag. Concurrent assign and deactivate never leave an active assignment on an inactive site.
- **AC-01.34** Given the sites UI, When the admin deactivates a site with active assignments, Then a confirmation dialog states that all N active assignments will be ended; Cancel changes nothing, Confirm deactivates and ends them. A site without active assignments deactivates without a dialog.
- **AC-01.35** Given a user who entered a wrong password 5 times, Then the account is locked and the token request gives `invalid_grant` even with the correct password; Given a refresh token of a locked or deleted user, When refreshed, Then `invalid_grant`.
- **AC-01.36** Given a signed-in admin, When they sign out, Then their refresh tokens are revoked (a later refresh gives `invalid_grant`); access tokens live 15 minutes.
- **AC-01.37** Given a document whose stored file is missing, When downloaded, Then `404` ProblemDetails; Given a stored file that fails decryption, Then `500` ProblemDetails without internal details, and the error is logged.
- **AC-01.38** Given a stream larger than 10 MB, When passed to the storage service, Then it is refused and no file is written.
- **AC-01.39** Forwarded headers are trusted only from the Docker network the reverse proxy runs in; a forwarded header from any other source is ignored.

### Gaps
- **GAP-01.1** (Medium) **Scheduled: robustness cycle.** No optimistic concurrency on `Site`: edit / edit and toggle / edit are last-write-wins (`UpdateSite.cs`, `SetSiteActive.cs`). Already on the roadmap (`xmin` from Slice 04).
- **GAP-01.2** (Medium) **Scheduled: robustness cycle (AC-01.32-34).** Deactivating a site with active assignments is allowed with no check or warning (`SetSiteActive.cs`); the toggle has no confirmation.
- **GAP-01.4** (Medium) **Scheduled: robustness cycle.** Lockout and `invalid_grant` for a removed / locked user are implemented but untested.
- **GAP-01.5** (Medium) **Scheduled: robustness cycle.** Sign-out does not revoke issued access tokens (valid up to 1 h); no API-level logout test.
- **GAP-01.7** (Medium) **Scheduled: robustness cycle.** A missing or corrupt stored file (`FileNotFound`, `CryptographicException` in `LocalFileStorageService.GetStreamAsync`) has no tested mapping to a user-facing status.
- **GAP-01.8** (Medium) **Scheduled: robustness cycle.** The storage service has no size cap and buffers whole files in memory; the 10 MB limit lives only in callers (`PdfUploadRules`).
- **GAP-01.3** (Low) The validator measures untrimmed length while the entity trims: 200 chars plus padding is rejected.
- **GAP-01.6** (Low) No password change / reset flow and no MFA; Identity default password rules only.
- **GAP-01.9** (Low) A crash between upload and database commit can leave an orphan encrypted file; no cleanup job.
- **GAP-01.10** (Low) No audit log of auth events or of site changes (who deactivated, old values); only audit columns.
- **GAP-01.11** (Low) Sites list has no paging; search is client-side.
- **GAP-01.12** (Low) The duplicate-name `409` is not covered end to end (unit tests mock the API).
- **GAP-01.13** (Low) Refresh-token expiry and sign-out in another tab have no E2E coverage.
- **GAP-01.14** (Low) Forwarded headers trust any proxy (`AuthSetup.cs`), safe only while the API publishes no port; no guard or test.
