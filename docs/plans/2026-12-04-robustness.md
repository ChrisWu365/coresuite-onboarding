# Plan: Robustness cycle (APPROVED by the human 2026-12-04, completed 2026-12-04)

Previous archives: `docs/plans/2026-12-04-slice-03-employees.md` (its cycle notes and environment facts still apply), `docs/plans/2026-12-03-slice-02-candidate-flow.md`, `docs/plans/2026-12-03-slice-01-auth-sites-storage.md`. Design source: `docs/reviews/2026-12-04-architecture-assessment.md` §3.

ACs: the "Robustness cycle" sections in `docs/slices/01-*.md` (AC-01.27-39), `02-*.md` (AC-02.35-39), `03-*.md` (AC-03.30-32), all CONFIRMED 2026-12-04. Every AC maps to a test named with its ID (`docs/rules/03-verification.md` §6).

## Human decisions (Human Gate 1, 2026-12-04)
- Site deactivation with active assignments: **ask for confirmation, then end all active assignments with the deactivation** (AC-01.32-34). API: `SetSiteActiveRequest.endActiveAssignments` (bool, default false); without it → 409 `errors.status` + extension `activeAssignmentCount`; the UI shows the confirmation dialog on that 409 and resends with the flag (race-safe: the server decides, not a pre-count). End date = today (Pacific/Auckland) or the assignment's start date if later (future-start assignments are allowed).
- Assignment dates: start ≥ employee start date; end ≤ today; future starts allowed.
- ChangesRequested resets link expiry to now + 7 days.
- Duplicate email: 409 `errors.email` on candidate create if an employee or a non-`Rejected` candidate has it (case-insensitive, trimmed); convert refuses (409) if an employee has it. (`Approved` blocks too, because converted candidates stay `Approved`.) Concurrency-safe (unique index or lock, not check-then-insert only).
- Sign-out revokes refresh tokens; access token lifetime 1 h → 15 min.
- Rate limiting: built-in `Microsoft.AspNetCore.RateLimiting` (no package), per client IP, 30 lookups/min and 10 uploads/min on public endpoints, 429 + `Retry-After`. Forwarded headers trusted only from the Docker network (closes GAP-01.14).
- "Candidate not found." text chosen by default (AC-02.39); confirm at Gate 2.

## Review cycles

### Cycle 1 — DONE (merged 2026-12-04): backend typed errors and one shared mapping (branch `feat/robustness-1`)
Scope (backend only; response shapes stay the same except AC-03.30):
- `SharedKernel`: `Error(ErrorKind Kind, string Code, string Message, string? Field = null)` with `ErrorKind { NotFound, Conflict, Validation, Forbidden }`; `Result` / `Result<T>` carry `Error?` instead of `string?`. Error catalogues (`SiteErrors`, `CandidateErrors`, `PortalErrors`, `EmployeeErrors`, `EmployeeSiteErrors`, entity constants such as `EmployeeSite.EndBeforeStart`) become `static readonly Error` instances; no string comparison of messages anywhere.
- One `ToActionResult` (and the 201 variant) shared by `AdminControllerBase` and `PublicControllerBase` (common base or extension in SharedKernel): NotFound → 404 Problem(detail); Conflict → 409 ValidationProblem under `Field ?? "status"`; Validation → 400 under `Field` (required for Validation); Forbidden → 403 Problem with extension `reason` = `Code` (portal's `expired` / `locked` reasons must stay byte-identical). Delete the four controller copies.
- `DomainExceptionHandler : IExceptionHandler` registered in `Program.cs`: stray `DomainException` → 409 ValidationProblemDetails under `errors.status` (AC-01.28). Remove handler-level `catch (DomainException)` blocks that only re-map to the same response; keep those that add context or a field.
- GAP-03.2: unknown site on assign → NotFound (AC-03.30).
- Tests: all existing API tests pass unchanged (they are the regression net for the shapes); new tests for the mapping per kind (AC-01.27), the exception handler (AC-01.28), AC-03.30. Regenerate `openapi.json`; if `schema.d.ts` changes, regenerate it and run frontend gates.

#### Cycle 1 outcome (read before cycle 2+)
- `SharedKernel/Error.cs` (`ErrorKind`, `Error(Kind, Code, Message, Field?)`), `ResultControllerBase.cs` (`ToActionResult`, `ToCreatedResult`, `ToProblem`; base of `AdminControllerBase` and `PublicControllerBase`), `DomainExceptionHandler.cs` (registered in `Program.cs`). New errors: add a `static readonly Error` to the feature's catalogue with the right Kind and `Field`; never add a controller-level mapping. `new DomainException(string)` = Conflict, code `domain_rule`, under `errors.status`. Validation errors require a `Field`.
- Handlers catch `DomainException` only when it carries a field (`AssignSite`, `EndAssignment`, `UpdateEmployee` return `exception.Error`); otherwise let it reach the handler (transaction rolls back on dispose).
- `Error.Code` is emitted only for Forbidden (`reason`). .NET 10 does not log exceptions handled by an `IExceptionHandler`, so expected refusals are not logged.
- Audit: passed, nits only; the null-guard nit was fixed. Using-directive ordering in six `*Responses.cs` files is a style nit left for the gates cycle (`.editorconfig`). Gates: 310 unit + 331 integration green.
- Tests: `ErrorMappingTests`, `DomainExceptionHandlerTests` (unit), `ErrorHandlingTests` (integration), `EmployeeSitesAssignTests.An_unknown_site_returns_404`.

### Cycle 2 — DONE (merged 2026-12-04): frontend error handling (AC-01.29, 01.30, 01.31, 02.39) (branch `feat/robustness-2`)
Router `defaultErrorComponent` (Retry + Go home) and root `notFoundComponent`; QueryClient `retry` never on 4xx, max 2 otherwise, tests use `retry: false`; `CandidateApiError.status`, hide Retry on 404; own error class for `documents-api.ts`; `site-api-error` extends `ApiFieldError`; remove per-page retry workarounds.

#### Cycle 2 outcome (read before cycle 3+)
- `ApiFieldError` carries an optional HTTP `status` (second constructor argument); every feature error class (`CandidateApiError`, `EmployeeApiError`, `SiteApiError`, `PortalApiError`, `DocumentApiError`, `MeApiError`, `SiteDetailError`) extends it and every API function passes `response.status`. New API functions must do the same: an `ApiFieldError` without a status is never retried.
- `src/api/query-retry.ts`: `shouldRetryQuery` retries only an `ApiFieldError` with status >= 500 or a network `TypeError`, at most twice; `createQueryClient()` is used by `main.tsx`. Tests use `retry: false` (`src/test/render-app.tsx`); to test the policy itself, build a client with `createQueryClient()`. No per-page `retry` overrides remain; do not add new ones.
- `src/components/layout/router-defaults.ts` (`RouteError` with Retry + Go home, `PageNotFound`) is spread into the router in both `main.tsx` and `render-app.tsx`.
- Decisions on errors use `status`, never message text (`user-panel.tsx` "Sign in again" = `MeApiError` 401). Candidate detail on 404: "Candidate not found." (confirmed by the human), link back, no Retry.
- Audit: no blockers; all 3 should-fix items and 2 nits fixed. Gates: 317 frontend tests, build, E2E 8/8 green.

### Cycle 3 — DONE (merged 2026-12-04): business-rule gaps (AC-01.32-34, 02.35-37, 03.31-32) (branch `feat/robustness-3`)
Site deactivation + confirmation dialog, assignment date checks (also fix the SonarCloud warning on `EndAssignment.cs:9`: a value-type request property must be nullable / `required` / `[JsonRequired]` to avoid under-posting; check the other request records for the same pattern), link expiry reset, duplicate email (migration likely). Backend then frontend; may split in two delegations.

#### Cycle 3 outcome (read before cycle 3b+)
- `Error` has optional `Extensions`, copied into 409/400 ProblemDetails by `ResultControllerBase` (`SiteErrors.HasActiveAssignments(n)` → `activeAssignmentCount`). Frontend reads it in `SiteApiError` (409 only); flow in `features/hr/sites/use-site-active.ts` + `deactivate-site-dialog.tsx`.
- `Sites/SiteLocks.cs`: `LockSiteForChangeAsync` (FOR UPDATE, deactivation), `LockSiteForUseAsync` (FOR SHARE, assign), `LockActiveAssignmentsAsync`, `LockAssignmentAsync` (EndAssignment). Lock order: employee → site → assignment rows; keep it.
- `WorkCalendar.Today(now)` (Pacific/Auckland) is the only "today"; no clock abstraction exists (handlers use `DateTimeOffset.UtcNow`). "End ≤ today" is a handler rule, not an entity rule (deactivation may end a future-start assignment on its start date). HR internals are visible to `CoreSuite.UnitTests` (`InternalsVisibleTo`).
- Duplicate email (`PersonEmails.cs`): advisory xact lock on the normalized email, then **decrypt-and-compare of every employee / open candidate** (emails use random-nonce AES-GCM). The human rejected this O(N) scan as not production grade → cycle 3b.
- `SendEmail` on create / regenerate stays optional (`= false`; existing tests require it). `[JsonRequired]` on `AssignSiteRequest.SiteId/StartDate`, `EndAssignmentRequest.EndDate`.
- Audit: no must-fix; should-fix race (unlocked EndAssignment read vs deactivation) fixed with `LockAssignmentAsync` + 2 concurrency tests; `WorkCalendarTests` added. Gates: 324 unit + 355 integration, 323 frontend, E2E 8/8. `sites.spec.ts` does not reach the dialog (needs a seeded assignment); covered by unit tests.

### Cycle 3b — DONE (merged 2026-12-04): email fingerprint + employee email uniqueness (branch `feat/robustness-3b`)
Human, 2026-12-04 at Gate 2 of cycle 3: (1) editing an employee's email must keep it unique; (2) replace the decrypt-every-row duplicate check with a production-grade design. Draft design (see the Gate 1 message; record the human's answers here once approved):
- `IFieldProtector.Fingerprint(value, purpose)`: HMAC-SHA256 with a subkey derived by HKDF from the data encryption key (domain-separated, no new secret), Base64. Deterministic blind index; the plaintext stays encrypted.
- Migration: nullable `email_fingerprint` on `hr.candidates` and `hr.employees`, indexed; set by the entities on every create / email change. Startup backfill of NULL fingerprints right after `MigrateAsync` (idempotent, before traffic). `PersonEmails` lookups become indexed `WHERE email_fingerprint = @fp` queries; the advisory lock stays (the rule spans two tables, so no single constraint can enforce it).
- Human answers (Gate 1, 2026-12-04): blind indexing confirmed as the standard pattern; (1) an open candidate other than the employee's own source candidate blocks an employee email change: **yes**; (2) unique index on `hr.employees.email_fingerprint` (partial, `IS NOT NULL`): **yes** — if the startup backfill hits an existing duplicate it fails startup with a clear error naming the clashing employee ids (never emails); (3) NOT NULL follow-up migration: **no**, column stays nullable, entities always set it. Full HMAC output (no truncation). Candidates get a non-unique index.
- New AC-03.33 (UpdateEmployee): 409 `errors.email` when another employee (or, if confirmed, an open candidate other than the employee's own source candidate) has the email; unchanged email is not a conflict.

#### Cycle 3b outcome (read before cycle 4+)
- Quality record: `docs/quality/cycles/2026-12-04-feat-robustness-3b.md`.
- `IFieldProtector.Fingerprint(value, purpose)`: HMAC-SHA256 under an HKDF subkey (`coresuite/fingerprint/v1`) of the data key; purpose length-prefixed (little-endian); full 32 bytes, Base64. A protected field opts in with `ProtectedField.Index` (`BlindIndex(Column, Purpose, Normalize)`); `FieldEncryptionInterceptor.Seal` sets it with the ciphertext. To make another encrypted field searchable, add a `BlindIndex`, a column and an index; never decrypt rows to search.
- `email_fingerprint` on `hr.candidates` (non-unique) and `hr.employees` (unique partial `ux_employees_email_fingerprint`). `EmailFingerprintBackfill` runs after the HR `MigrateAsync` and fails startup naming clashing employee ids. The migration was hand-written (no `dotnet-ef` installed); snapshot verified by the audit.
- Email uniqueness: advisory lock on the normalized email + indexed lookups in create candidate, convert and `UpdateEmployee` (only on a real change, after the employee row lock). Unique-index violation in `UpdateEmployee` also maps to 409 `errors.email`.

### Cycle 4 — DONE (merged 2026-12-04): security and storage (AC-01.35-39, 02.38) (branch `feat/robustness-4-security`)
Lockout / invalid_grant tests, sign-out revocation + 15 min tokens, missing / corrupt file mapping, storage size cap, rate limiting + portal 429 message, forwarded-headers trust.

#### Cycle 4 outcome (read before the next plan)
- Quality record: `docs/quality/cycles/2026-12-04-feat-robustness-4-security.md`.
- Sign-out (`ConnectController.Logout` + `Auth/TokenRevoker.cs`) revokes every token and authorization of the subject **only when OpenIddict validated the `id_token_hint`**; the login cookie alone signs out but revokes nothing (logout CSRF, audit F1). Access tokens live 15 min.
- `ForwardedHeadersSetup.cs`: For / Proto / Host, `ForwardLimit` 1, loopback only by default; `ForwardedHeaders__TrustContainerNetwork=true` (set on `api` in `docker-compose.yml`) adds the subnets of the container's own interfaces at startup, so parallel compose projects need no fixed subnet.
- `PublicRateLimiting.cs`: fixed 1-min window per `RemoteIpAddress`; lookup policy on `PublicControllerBase` (all public endpoints incl. submit), upload policy on the upload action; 429 + `Retry-After` + ProblemDetails. `RateLimiting:LookupsPerMinute` / `UploadsPerMinute` default 30 / 10, values outside 1-100000 fail startup. `ApiFactory` sets 100000; rate-limit tests build their own host. Integration tests set the client IP with `X-Test-Remote-Ip` (`ClientAddressFilter`, test project only).
- Storage: `IFileStorageService.MaxContentBytes` (10 MB) is the single cap (`PdfUploadRules` points at it); `LocalFileStorageService` reads capped before creating anything. Decryption failure → `StoredFileUnreadableException` → `StoredFileExceptionHandler` (logs at Error, bare 500).
- `[ProducesResponseType]` on an abstract controller base is not emitted into OpenAPI; declare it on the concrete controller.
- Portal: `PortalApiError` maps 429 to `tooManyAttemptsMessage` by status.
- **Open check after deploy (human + Main Session)**: confirm the VPS passes real client IPs to Caddy, or all visitors share one rate-limit budget. `dig AAAA <domain>`; if an AAAA record exists, check `ip6tables` in `/etc/docker/daemon.json`; then 31 lookups with a fake token from one network → 429, while a phone on mobile data still works.
- Process change (human, 2026-12-04): the review-cycle size rule now counts about 10 hand-written production files (tests, generated files, docs excluded), sized at Gate 1 (AGENTS.md §4 Phase 3, §7 step 2).

## Quality records

Agent runs, audit findings with resolutions, test changes, gate and pipeline results per cycle: `docs/quality/README.md` (one row per cycle) and `docs/quality/cycles/` (AGENTS.md §7 step 6a). Cycles 1-3 of this plan were moved there from the former usage log on 2026-12-04.

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done 2026-12-04) → ~~robustness cycle~~ (done 2026-12-04, `docs/plans/2026-12-04-robustness.md`; typed `Result` errors + one shared mapping, `IExceptionHandler` for `DomainException`, router `defaultErrorComponent` / `notFoundComponent`, QueryClient retry defaults; **before Slice 04**) → gates cycle (`.gitattributes` eol, OpenAPI drift check in CI, `AnalysisLevel latest-recommended` + `EnforceCodeStyleInBuild` + `.editorconfig`, measure first) → architecture cycle (ArchUnitNET, approved package, five rules, baseline if needed) → docs cycle (promote conventions to `docs/rules/`, fix drifted rule text, `05-golden-sample.md`, AGENTS.md step 7a). Note: the robustness cycle was planned before Slice 04 and is done; next is the gates cycle. Optimistic concurrency (`xmin`) applies from Slice 04 on for long-lived edit forms. Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

## Carried into the robustness cycle (from Slice 03 cycle 5, human 2026-12-04)

- **Medium AC gaps (human, 2026-12-04)**: GAP-01.2 / GAP-03.1 (site deactivation with active assignments: the business rule needs a Phase 1 question), GAP-03.2 (unknown site on assign → 404), GAP-03.3 (assignment date cross-checks), GAP-01.7 (missing / corrupt stored file → defined status), GAP-01.8 (size cap inside the storage service), GAP-02.2 (link expiry on ChangesRequested), GAP-02.5 (duplicate candidate / employee email), GAP-02.1 (public endpoint rate limiting), GAP-01.4 (lockout / `invalid_grant` tests), GAP-01.5 (token revocation on sign-out). GAP-01.1 / GAP-03.5 (last-write-wins) stay with the roadmap's `xmin` item from Slice 04. Expect to split the cycle into several review cycles; each gap becomes new ACs in its slice doc at Human Gate 1.

- Candidate detail shows Retry on a 404: `CandidateApiError` has no `status`. Give it a `status` (like `EmployeeApiError`), hide Retry on 404, and decide a "Candidate not found" text with the human.
- Frontend error classes: `src/api/documents-api.ts` throws `CandidateApiError` for any document download; `src/api/site-api-error.ts` does not extend `ApiFieldError`. Fold both into the typed-error / shared-mapping work.
- QueryClient retry defaults: the Retry tests wait up to 10 s because of the default 3 retries (`src/test/render-app.tsx` shares the client); set test and app retry defaults deliberately.

## Environment facts

- Frontend gates: `npm run lint && npm run type-check && npm run test && npm run build` (lint is type-aware, ~25 s). `npm run build` rewrites `src/routeTree.gen.ts` with line endings only: `git checkout` it before committing.
- Boundary rule: `frontend/eslint.config.js` (`eslint-plugin-boundaries`); fix violations by moving code to `features/<module>/shared/` or `src/api/`, never by exceptions. Cross-feature composition happens in route files (render prop pattern, see `routes/employees/$employeeId.tsx`).
- Browser E2E recipe: stop the human's stack (`docker compose -p human-resource-management stop`), `docker compose -p coresuite-e2e up -d --build`, wait for `https://localhost/api/health` = 200, `npm run e2e` with `ADMIN_EMAIL` / `ADMIN_PASSWORD` from `.env`, `down -v`, then `start` the human's stack. The human gave standing permission (2026-12-04) to stop and restart their stack for E2E; do it without asking.
- Backend `dotnet test` prints its summary in Chinese (`已通过!`, `失败`, `通过`): grep for those, not "Passed!".
- SonarCloud PR analysis still needs the project rebound to this repository (push-to-main analysis works).
- Main Session usage: before handing over at the end of a cycle, run `node scripts/session-usage.mjs <current session id prefix>` for the quality record's `Main | orchestrator` row (no `/cost` needed). When one session spans several cycles, subtract the previous cycle's figures.
- Data key rotation (none exists yet) must also recompute every `*_fingerprint` column: the backfill only fills NULLs (audit finding F4 of cycle 3b).
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
