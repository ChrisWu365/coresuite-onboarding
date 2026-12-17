# Backend Engineering Rules (.NET 10)

## 1. Locked Tech Stack
- **Runtime & Language**: .NET 10 (LTS) / C# 14 with `<Nullable>enable</Nullable>` and `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
- **Web Framework**: ASP.NET Core **Controllers** (`[ApiController]`), kept strictly thin (≤ 15 lines per action).
  - Controllers are ONLY responsible for HTTP routing, `[Authorize]` policy enforcement, model binding, and delegating execution to the vertical slice `Handler`.
  - **NEVER** put business logic, `DbContext` queries, or state transitions inside a Controller.
  - Every action MUST declare explicit return types (`ActionResult<TResponse>`) so the generated OpenAPI specification is 100% accurate for the frontend. Exception: a file download returns a plain `ActionResult` (the body is a stream, not a schema) and declares its responses with `[ProducesResponseType]` (see `DocumentsController.Download`).
- **AuthN / AuthZ**: **OpenIddict** embedded in `CoreSuite.Api`, backed by PostgreSQL (OAuth2 / OIDC Authorization Code Flow + PKCE).
- **Persistence**: EF Core 10 + Npgsql (PostgreSQL 16).
- **Validation & State Machines**: `FluentValidation` for request validation; `Stateless` for domain state transitions.

## 2. Architecture: Modular Monolith with Vertical Slices
Traditional N-Layer (Controller-Service-Repository) architecture is prohibited. Enforce this exact structure:
```text
backend/
├── CoreSuite.slnx
├── src/
│   ├── CoreSuite.Api/                  # Entrypoint, OpenIddict setup, exception-handler registration, OpenAPI export
│   ├── CoreSuite.SharedKernel/         # AuditableEntity, AuditInterceptor, ICurrentUser, Result / Error, ResultControllerBase, exception handlers,
│   │                                   # field encryption, file storage, email, rate limiting
│   └── Modules/                        # Isolated business modules (NO cross-module SQL joins!)
│       ├── CoreSuite.Modules.Identity/ # Users, roles, permissions
│       └── CoreSuite.Modules.[Name]/   # Domain module (e.g. Hr)
│           ├── <Entity area>/          # Domain: entities, configurations, *Locks.cs (e.g. Employees/, Sites/)
│           └── Features/<Area>/        # One controller per feature area (e.g. EmployeesController.cs)
│               ├── <Area>Response(s).cs # Response records, the area's error catalogue, area-shared queries
│               └── <Slice>/            # e.g. AssignSite/AssignSite.cs: request record + validator + handler
└── tests/
    ├── CoreSuite.UnitTests/
    └── CoreSuite.IntegrationTests/
```
- **A slice** is a folder under `Features/<Area>/` holding the request record, its `AbstractValidator<TRequest>` and its `*Handler` (one file or several). The area's controller derives `AdminControllerBase` (admin API) or `PublicControllerBase` (anonymous `api/public/...`) and calls the handler. Validators run before the action through `[ValidateRequest]`; value-type request members are `[property: JsonRequired]` so a missing member is rejected instead of read as a default.
- **Sizing a slice at Human Gate 1**: a review cycle delivers one whole slice (AGENTS.md §4). List every hand-written production file the design touches, including SharedKernel changes, DI registration and controller wiring, which plans tend to miss (Slice 04 cycle 2 planned about 10 and landed at 15). When the list is too large to review in one sitting, propose at Gate 1 to split the slice into two slice docs along AC groups; the human decides.
- **Strict Module Boundaries**: Module A must NEVER access Module B's `DbContext` or tables directly. Cross-module communication is allowed ONLY via public query interfaces (`IModuleBQueries`). The one so far is `ITenantDirectory` (declared in SharedKernel, implemented by the Identity module).
- **Audit Trail**: Core business entities must inherit from `AuditableEntity` (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy` in UTC). Business actions also write an `AuditLog` row in the same `SaveChanges` (`db.AddEmployeeAction(...)`, `Auditing/AuditLog.cs`).

- **Tenants** (Slice 29, PRD §14): every admin request names its tenant in the `X-Tenant-Id` header, and `TenantAccessGuard` (Identity module) checks it against membership in the database on every request, never against the token. It is the only place that decides about tenant access; no handler repeats the check.
  - Every controller endpoint under `api/` says how it gets its tenant through `[TenantAccess(TenantAccessMode.…)]`: `Member` (inherited from `AdminControllerBase`), `PortalLink` (inherited from `PublicControllerBase`; `PortalLinkTenants` finds it from the token hash, and the header is ignored) or `None` (only `MeController`). A test fails for an endpoint without it.
  - **Tenant data** (Slice 39): every `hr` table belongs to a tenant except the shared `document_types`. A new entity calls `.IsTenantOwned()` in its configuration, and `.IsReferencedWithinTenant(table)` when another tenant table references it; foreign keys between tenant tables then become `(tenant_id, x_id)` by themselves (`Tenancy/TenantModel.cs`). `tenant_id` is a shadow property: Finbuckle sets it on insert, filters every EF query by it and refuses a change. Tests fail for a table without the column and for a foreign key without the tenant.
  - **Raw SQL names the tenant itself**: every `FromSql` / `SqlQuery` / `ExecuteSql` on a tenant table has `tenant_id = {db.RequiredTenantId()}` inside the statement, an `INSERT` writes it, and an advisory lock key includes it. EF puts its own filter outside a `FromSql`, too late for a lock or a `LIMIT`. A source scan (`TenantSourceRulesTests`) fails without it.
  - `IgnoreQueryFilters` is allowed only in `Tenancy/PortalLinkTenants.cs`. The source scan lists the files that may bypass the filter or set a tenant, and forbids the `Raw` / `Interpolated` SQL forms and `NpgsqlCommand`. Work outside a request (start-up, email worker) gets the tenant ids from `ITenantDirectory` and runs per tenant in `TenantScope.RunAsync`; a context binds its tenant when it is created, so the tenant is set before anything is resolved from the scope.
  - A unique rule that people see (names, titles, keys, emails) is unique per tenant: its index starts with `tenant_id`. Token hashes and storage keys stay unique across the installation.
  - A missing tenant is `403` `tenant_required`; an unknown one and one the user does not belong to are both `403` `tenant_forbidden`. The server never guesses a tenant.
  - Finbuckle stays pinned to an exact 10.x version, never 11 or later (maintenance fee; needs a human decision).

## 3. Architecture Tests
`backend/tests/CoreSuite.UnitTests/ArchitectureTests.cs` (ArchUnitNET) enforces five rules on every `dotnet test`:
1. Controllers do not depend on a `DbContext`.
2. A module depends on another module only through a public `I*Queries` interface.
3. SharedKernel depends on no `CoreSuite.Modules.*` or `CoreSuite.Api` type.
4. A slice's `*Handler` is used only by its own slice, its area's controller and the module's `DependencyInjection`. Logic several slices share goes into an area-level query or extension (pattern: `Features/Candidates/CandidateDetailQuery.cs`, `LoadCandidateDetailAsync`), never through another slice's handler.
5. Domain code (module namespaces outside `Features`; the Identity module is excepted because it is built on ASP.NET Core Identity) does not use `Microsoft.AspNetCore.*`; use BCL equivalents (`System.Buffers.Text.Base64Url`).

Never add an exemption to these rules without human approval at a gate.

## 4. Error Contract
- Expected failures are `Result` / `Result<T>` carrying an `Error(ErrorKind Kind, string Code, string Message, string? Field, Extensions?)` (`CoreSuite.SharedKernel/Error.cs`). Each area keeps its errors as `static readonly Error` instances in a catalogue (`EmployeeSiteErrors`, `SiteErrors`) or on the entity (`EmployeeSite.EndBeforeStart`). Never compare message strings.
- `ResultControllerBase` (base of both controller bases) holds the only mapping: `ToActionResult`, `ToCreatedResult` (201), `ToProblem`.
  - `NotFound` → 404 `ProblemDetails` with the message as `detail`.
  - `Conflict` → 409 `ValidationProblemDetails` under `errors.<Field ?? "status">`.
  - `Validation` → 400 under `errors.<Field>`; a validation error must name its field.
  - `Forbidden` → 403 `ProblemDetails` with extension `reason` = `Code`.
  - `BadGateway` → 502 `ProblemDetails`: an outside service (Resend) failed and nothing was changed (`ContractErrors.EmailFailed`).
  - `Extensions` are copied into the 400 / 409 body (e.g. `activeAssignmentCount`).
  - New errors get a catalogue entry with the right kind and field; never add a controller-level mapping.
- `DomainException` (`new DomainException(error)`, or `new DomainException(message)` = Conflict code `domain_rule`) signals a broken business rule inside an entity. A handler may catch it around the entity call and return `exception.Error` as a failed `Result` (`AssignSite.cs`, `EndAssignment.cs`); do not add a catch that only re-maps to the same response. Uncaught, it reaches `DomainExceptionHandler` (409 under `errors.status`) and the transaction rolls back on dispose.
- Unreadable stored files throw `StoredFileUnreadableException` → `StoredFileExceptionHandler` (logged at Error, bare 500).
- `[ProducesResponseType]` on an abstract controller base is not emitted into OpenAPI; declare it on the concrete controller.

## 5. Persistence & Concurrency
- **Mappings**: explicit snake_case `IEntityTypeConfiguration` next to the entity (`Employees/EmployeeSiteConfiguration.cs`), schema per module (`hr`).
- **Migrations**: scaffold with the repo's local tool `dotnet-ef` (pinned in `dotnet-tools.json` at the repo root; run `dotnet tool restore` once per machine, never install it globally); after `dotnet restore backend/CoreSuite.slnx`, from `backend/`: `dotnet ef migrations add <Name> -p src/Modules/CoreSuite.Modules.Hr -s src/CoreSuite.Api --context HrDbContext -o Migrations --no-build`.
  - Expression or partial indexes EF cannot model are hand-written SQL in the migration (`AddSites`, `ix_sites_name_lower`).
  - A destructive migration (data deleted or rewritten) is shown to the human at Human Gate 2. A hand-written migration needs its snapshot checked in the audit.
  - Startup migrations, seeding and key checks sit behind `AuthSetup.IsOpenApiBuild`: the build-time OpenAPI export boots the app without a database.
- **Row locks**: a change that reads, decides and writes runs in a transaction that locks its rows first, with lock helpers as `HrDbContext` extensions in `*Locks.cs` (`EmployeeLocks.LockEmployeeByIdAsync`, `SiteLocks`).
  - Use `FOR UPDATE` when the row changes, and `FOR SHARE` when the row must stay unchanged while the caller relies on it (`LockSiteForUseAsync`).
  - Keep the lock order employee → site → assignment rows.
  - Commit with `CancellationToken.None`: once COMMIT is sent, abandoning it leaves the outcome unknown.
  - A transition handler runs in this order: transaction → lock (404) → lazy expiry (409) → entity `EnsureCan…` check (409) → side effect (email, file) → transition + audit in one save → commit (`SendContract.cs`, `SignContract.cs`). The check runs before any file is stored, so a refused request leaves no orphan file.
  - The lock may be held across a slow side effect (Resend up to 10 s, a file write) when that is what serialises it with concurrent transitions: the employee is emailed at most once, and no signed PDF lands on a cancelled contract.
- **Lazy expiry**: a status that lapses by date is derived on read (`Contract.EffectiveStatus(today)`) and persisted on the next write: `ContractExpiry.ExpireIfLapsedAsync` fires the transition, writes the audit row, commits, and the handler returns 409. There is no background job.
- **Email**: `IEmailSender.SendAsync(kind, to, subject, body, ct, attachments?)` and `SendBatchAsync(IReadOnlyList<BatchEmail>, ct)` (each `BatchEmail` carries its `Kind`) (up to `IEmailSender.MaxBatchSize` = 100 emails, no attachments, one `BatchEmailResult` per email by index) in SharedKernel form the only email port; extend it rather than adding a second one. The batch uses Resend's permissive mode: a whole-request failure throws, a rejected email comes back as a failed result with the fixed reason `EmailRejected` (never the provider message). Only the exception type of a failed send is logged (provider error responses can echo the recipient address). `ResendEmailSender` (Resend SDK over HTTPS, 10 s timeout, no retries in the sender, `ThrowExceptions = true`) is registered by `AddResendEmail` behind the `MeteredEmailSender` decorator, which counts every email (`coresuite.email.messages`, tags `email.kind` and `outcome` = `sent` / `failed`; a cancelled send is not counted). The `kind` is the `EmailTemplateKey` name (`TemplateTest` for the test email), never an address or id; an empty `Resend:ApiKey` switches email off (send throws), a key without a valid `Resend:From` stops startup, so there is no local mail sink.
  - An email that is the outcome of a transition the admin waits for (sending a contract) is sent synchronously under the row lock. An email that must never fail or slow the request (H&S link emails after an assignment) goes through the outbox (`Outbox/`): `EmailOutboxQueue` inserts the job inside the caller's transaction, so it exists exactly when the change commits; the partial unique index allows one `Pending` job per `(kind, employee)`.
  - `EmailOutboxWorker` calls `EmailOutboxTurns` every tick: the tenants take turns of at most one batch of 100 until none has a due job, and a tenant whose turn fails is skipped until the next tick. `EmailOutboxProcessor.ProcessTurnAsync` sends one batch in one transaction: claim with `FOR UPDATE SKIP LOCKED` (`ClaimDueEmailsAsync`), share-lock the employees in id order, fail ineligible ones (`NotEligibleCode`), read recipients at send time (no address is stored), prepare links in memory (`HsLinkService.Prepare`), send one batch, then per job store the link (`StoreAsync`) and `MarkSent`, or `AttemptFailed`. A link is stored only for an accepted email, so a failed send leaves the previous link valid and needs no savepoint; a crash after Resend accepted a batch resends that batch (duplicates carry links that were never stored). Job status changes only through `EmailOutboxItem`'s state machine, never SQL.
  - A request that must override a queued job (copying a new link cancels the link emails) locks those jobs with a waiting `FOR UPDATE` after its employee share lock (`LockHsLinkJobsToCancelAsync`), never `SKIP LOCKED`: it waits for an in-flight send, and READ COMMITTED re-checks the status filter after the wait.
- **Bulk writes**: a write that can cover the whole workforce (assign to all, queue link emails, retry-all audit rows) is set-based, `INSERT … SELECT FROM unnest(...)` with rows built by the entity's factory, inside the caller's transaction (EF tracking took 6.3 s for 20,000 rows, set-based about 2 s). A duplicate then surfaces as a bare `PostgresException`; catch it by constraint name. Status changes stay per entity through the state machine.
- **Token links**: candidate and employee H&S links use `CandidateToken` (32 random bytes, only the SHA-256 hash stored) with one issuer per link kind (`CandidateLinkService`, `HsLinkService.IssueAsync`); issuing replaces the previous link. Public endpoints look the owner up by token hash only and reveal nothing on 404 / 403. A new public route is added to `CandidatePortalSecurityTests.The_public_surface_is_exactly_the_approved_routes_and_candidates_cannot_download` and to the public rate limit (policies in `PublicRateLimiting`: lookups 30 (entry lookup, summary, resend), uploads 10, valid-link 120 (step saves, submit, signing, quiz/read, and the in-journey reads: agreement, agreement PDF, signed agreement, induction, induction PDF, signed H&S acknowledgement) per minute per IP; a route picks one with `[EnableRateLimiting]`). Both controller bases carry `[NoStore]` (`Cache-Control: no-store`, `X-Content-Type-Options: nosniff`), so responses with personal data are never cached.
- **One definition per derived rule**: a rule computed in more than one place has one helper both use (superseded H&S rows: `HsAcknowledgementRows.RowsOfEmployee`; H&S eligibility: `HsAcknowledgement.AllowedStatuses()`). A frontend constant mirroring it names the backend source in a comment (`ELIGIBLE_STATUSES`, `MAX_SELECTED`).
- **Unique rules**: keep a pre-check for the friendly error, and back it with a unique index whose violation is caught by constraint name (`PostgresErrorCodes.UniqueViolation` + `ConstraintName`, see `AssignSite.cs`). A rule spanning two tables, which no single constraint can enforce, uses a transaction-scoped advisory lock on the normalized key (`PersonEmails.cs`).
- **Case-insensitive lookups**: an interpolated `FromSql` (`lower(name) = lower({name})`) matching an expression index; Npgsql translates no analyzer-clean LINQ form. `SqlQueryRaw` with interpolation is rejected by EF1002; use `SqlQuery`.
- **Encrypted fields** (`IFieldProtector`, random-nonce AES-GCM) are searched only through a blind index (`ProtectedField.Index` / `BlindIndex`, a fingerprint column and an index), never by decrypting rows.
- **Dates**: `WorkCalendar.Today(now)` (Pacific/Auckland) is the only "today"; timestamps are UTC (`DateTimeOffset.UtcNow`).
- **Optimistic concurrency**: long-lived edit forms where a lost update matters use an `xmin` token → 409 "changed by someone else, reload". Short state transitions keep pessimistic row locks; contracts have no edit form (title not editable), so they use row locks only.
  - Pattern (`EmailTemplates/`): map `uint Version` as `HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken()` (Npgsql never creates the system column); the request carries `version`; the handler locks the row (`SELECT *, xmin … FOR UPDATE`, `xmin` named because `SELECT *` omits system columns), compares the version → 409 `Conflict` on field `version`, then saves and returns the new version.

## 6. Analyzers & Code Style
- `AnalysisLevel latest-recommended`, `EnforceCodeStyleInBuild` and `GenerateDocumentationFile` (CS1591 off) are on in `backend/Directory.Build.props`; rule settings live in `backend/.editorconfig`, each exception with a written reason. Fix findings, never suppress them (`#pragma warning disable`, `[SuppressMessage]`) without human approval at a gate. The one approved suppression is CA1720 on the domain term `ContractStatus.Signed` (2026-12-05); any other CA1720 hit is renamed.
- A new build-config file at the `backend/` root must also be copied into the api image (`src/CoreSuite.Api/Dockerfile`), or the CI image build diverges from the local build.
- Logging uses `[LoggerMessage]` partial methods (CA1848).
- **Log privacy** (Slice 18, Privacy Act 2020): every log entry goes to Loki through OpenTelemetry, so an entry carries ids, codes, reasons, route templates and exception type names only, never a token, name, email address, phone, IRD or bank number, health text or a raw request path (portal paths contain the token). OpenTelemetry log scopes stay off (`IncludeScopes = false`: ASP.NET scopes carry `RequestPath`). A public controller that serves token links carries `[LogPortalRejections]` (unknown and expired links are logged with the route template). `ObservabilityPrivacyTests` runs the whole candidate journey against a capturing logger; extend it when a slice adds a journey step.
- XML-doc `<summary>` text on API records and endpoints flows into `openapi.json` and `schema.d.ts`: write it for API consumers, and use `<c>Name</c>` instead of `<see cref>` in contract types.
- Do not run `dotnet format style --diagnostics IDE0005`: it rewrites far more than the unused usings. Remove flagged usings by the build output's line numbers.
- A nullable enum property would make the shared enum schema itself nullable (every use of the enum would accept `null`); `OpenApiEnumNullStripper` (`CoreSuite.Api`) removes `null` from enum schemas while the property stays nullable. Keep it registered when adding nullable enum properties.
- After any contract change, commit the regenerated `openapi.json` (and `schema.d.ts`): CI fails on a stale generated file.
