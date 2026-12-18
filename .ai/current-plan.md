# Current plan

Delivery unit: one complete vertical slice per review cycle (AGENTS.md §4). Durable conventions: `docs/rules/01`-`05`. Finished slices: `docs/retrospectives/`.

## Slices

Status: `TODO` / `IN_PROGRESS` / `DONE`. The next session continues the `IN_PROGRESS` slice, otherwise starts Phase 1 of the first `TODO` slice.

- [x] 00 Platform hardening, gates and process — `DONE` ([retro](../docs/retrospectives/00-platform-hardening.md))
- [x] 01 Auth, sites and storage — `DONE` ([retro](../docs/retrospectives/01-auth-sites-and-storage.md))
- [x] 02 Candidate flow — `DONE` ([retro](../docs/retrospectives/02-candidate-flow.md))
- [x] 03 Employee profile and sites — `DONE` ([retro](../docs/retrospectives/03-employee-profile-and-sites.md))
- [x] 04 Employment contracts — `DONE` ([retro](../docs/retrospectives/04-employment-contracts.md))
- [x] 05 H&S acknowledgements — `DONE` ([retro](../docs/retrospectives/05-hs-acknowledgements.md))
- [x] 06 Lifecycle, offboarding and dashboard — `DONE` ([retro](../docs/retrospectives/06-lifecycle-offboarding-dashboard.md))
- [x] 07 Email delivery through Resend — `DONE` ([retro](../docs/retrospectives/07-email-resend.md))
- [x] 08 Email template management — `DONE` ([retro](../docs/retrospectives/08-email-templates.md))
- [x] 09 Managed deployment secrets — `DONE` ([retro](../docs/retrospectives/09-deploy-secrets.md))

- [x] 10 NZ onboarding details — `DONE` ([retro](../docs/retrospectives/10-nz-onboarding-details.md))
- [x] 11 Magic link lifecycle — `DONE` ([retro](../docs/retrospectives/11-magic-link-lifecycle.md))
- [x] 12 Contract template center — `DONE` ([retro](../docs/retrospectives/12-contract-template-center.md))
- [x] 13 Onboarding state machine and contract generation — `DONE` ([retro](../docs/retrospectives/13-onboarding-state-machine.md))
- [x] 14 CCLA e-signature — `DONE` ([retro](../docs/retrospectives/14-ccla-e-signature.md))
- [x] 15 H&S templates and quiz — `DONE` ([retro](../docs/retrospectives/15-hs-templates-and-quiz.md))
- [x] 16 H&S induction — `DONE` ([retro](../docs/retrospectives/16-hs-induction.md))
- [x] 17 Activation queue — `DONE` ([retro](../docs/retrospectives/17-activation-queue.md))

- [x] 18 Observability: metrics, logs and alerts — `DONE` ([retro](../docs/retrospectives/18-observability.md))
- [x] 19 Public rate limits per link — `DONE` ([retro](../docs/retrospectives/19-public-rate-limits-per-link.md))
- [x] 20 Starter content: email sign-off and sample templates — `DONE` ([retro](../docs/retrospectives/20-starter-content.md))

- [x] 21 Design system and app shell — `DONE` ([retro](../docs/retrospectives/21-design-system-and-shell.md))
- [x] 22 People redesign: employees and candidates — `DONE` ([retro](../docs/retrospectives/22-people-redesign.md))
- [x] 23 Operational dashboard — `DONE` ([retro](../docs/retrospectives/23-operational-dashboard.md))
- [x] 24 Compliance, email and sites redesign — `DONE` ([retro](../docs/retrospectives/24-admin-screens-redesign.md))
- [x] 25 Public candidate and H&S portals redesign — `DONE` ([retro](../docs/retrospectives/25-public-portals-redesign.md))

- [x] 26 Rehire and one email per person — `DONE` ([retro](../docs/retrospectives/26-rehire-and-person-identity.md))
- [x] 28 Masking personal details on admin pages — `DONE` ([retro](../docs/retrospectives/28-pii-masking.md))
- [x] 27 Assignment and offboarding dates — `DONE` ([retro](../docs/retrospectives/27-assignment-and-offboarding-dates.md))

Slices 26-27 deliver PRD §12 (split at Gate 1b, human 2026-12-14): 26 rehire and one email per person, then 27 dates. Both merged (26 on 2026-12-14, 27 on 2026-12-15). The multi-tenancy slices below are next.

- [x] 36 Backup and restore — `DONE`, human steps open ([retro](../docs/retrospectives/36-backup-and-restore.md))
- [x] 29 Tenants and access — `DONE` ([retro](../docs/retrospectives/29-tenants-and-access.md))
- [x] 39 Tenant data isolation — `DONE`, human steps open before its deploy ([retro](../docs/retrospectives/39-tenant-data-isolation.md))
- [x] 30 Tenant isolation in the database — `DONE` ([retro](../docs/retrospectives/30-database-tenant-isolation.md))
- [x] 37 Tenant status and screens — `DONE` ([retro](../docs/retrospectives/37-tenant-status-and-screens.md))
- [x] 31 Roles and permissions — `DONE` ([retro](../docs/retrospectives/31-roles-and-permissions.md))
- [x] 40 Withholding sensitive details — `DONE` ([retro](../docs/retrospectives/40-withholding-sensitive-details.md))
- [x] 41 Log of who viewed sensitive details — `DONE` ([doc](../docs/slices/41-sensitive-details-view-log.md), [retro](../docs/retrospectives/41-sensitive-details-view-log.md))
- [x] 32 Account security and two-factor sign-in — `DONE`, holds the former slice 38, human steps open before its deploy ([doc](../docs/slices/32-account-security.md), [retro](../docs/retrospectives/32-account-security.md))
- [ ] 33 Invitations and members — `TODO` ([doc](../docs/slices/33-invitations-and-members.md))
- [ ] 34 Platform administration — `TODO` ([doc](../docs/slices/34-platform-administration.md))
- [ ] 42 Recovery and company name — `TODO`, split from 34 ([doc](../docs/slices/42-recovery-and-company-name.md))
- [ ] 35 Custom roles — `TODO`, after the first customer, only when one needs it ([doc](../docs/slices/35-custom-roles.md))

Slices 29-42 deliver PRD §14 (multi-tenancy; approved by the human, 2026-12-16). **The list order above is the delivery order, not the numbers.** On 2026-12-18 the human merged 38 into 32 and split 42 from 34; ACs keep their IDs. No second tenant can be created before 34, so each slice can ship alone. After 42 comes the launch checklist in PRD §14. Each slice's ACs are `DRAFT` until its own Gate 1a.

## Reference facts

Facts from finished slices, read only when the work touches the area:

- `docs/rules/reference/operations.md`: CI, Compose, deploy, secrets, backups, rate limits, tooling failures
- `docs/rules/reference/hr-domain.md`: candidates, onboarding, agreements, H&S, employees, email jobs, audit history
- `docs/rules/reference/frontend.md`: shared components and page facts
- `docs/rules/reference/tests-and-briefs.md`: test pitfalls, checks for planning and for sub-agent briefs

## Active design notes

None: slice 32 is done; the next slice (33) starts at Phase 1.

## Improvement on trial

Slice 33 onwards (human, 2026-12-18, Gate 2 of slice 32): an E2E step that needs a signed-out browser opens a new browser context, as `clearCookies()` leaves the SPA signed in (`.claude/agents/frontend-dev.md` step 3, `docs/rules/reference/tests-and-briefs.md`). Judge it in the next retrospective §4: no gate 4 rerun caused by sign-in state. Kept from slice 41: `frontend-dev` runs every spec importing a changed `src/test/` file (not exercised in slice 32). Next candidate: a fresh `code-auditor` for second rounds instead of a resumed one.

## Open items

### CI and human steps

- Run 50210250446 (merge of slice 41, 2026-12-18): green, `sonar` included.
- Slice 31, human step before its **deploy**: every existing membership becomes `Owner` (AC-31.1). Check first that `identity.tenant_members` holds only people who should be owners.
- Slice 30, human steps before it is **deployed** (2026-12-17): add the secret `POSTGRES_APP_PASSWORD` to the GitHub `production` environment (`openssl rand -hex 24`, different from `POSTGRES_PASSWORD`); without it the render step fails. The steps of slices 36 and 39 below come first. Every `.env` (local, rehearsal) needs it too.
- Slice 39, human steps before it is **deployed** (2026-12-17): slice 36's steps below come first; then rehearse the `Slice39TenantData` migration on a restored copy of a production backup and add the result to the slice 39 retrospective. Rolling the app back does not revert the database, and the migration's Down fails once two tenants share a site name or template title.
- Slice 36, human steps before slice 29 is **deployed** (slice 29 can be built meanwhile): make the two key pairs, re-run `bootstrap-vps.sh` with the public keys (a deploy over existing data is refused until then), deploy, set up the daily fetch task, and rehearse one restore on another machine with a version newer than the backup (AC-36.17, AC-36.13). Time and result go into the slice 36 retrospective (`deploy/README.md`, "Backups").
- Production (2026-12-14): Grafana is **stopped** on the VM (`docker compose stop grafana`) to end its disk thrashing; Gotenberg restarted, previews work again. The next manual `deploy.yml` run brings Grafana back with the `fix/18-grafana-memory` settings (512 MB, no default plugins); afterwards check `docker stats --no-stream` (Grafana BlockIO flat, memory well under 512 MB), `cat /proc/pressure/io` (avg60 near 0) and `free -m` (available memory: limits now total 3.75 GB of 3.9 GB, no swap). Grafana 13 keeps no downloaded plugins in the `grafana_data` volume (checked on the VM: `/var/lib/grafana/plugins` empty), so no cleanup step is needed.
- Before the next manual deploy, the human adds the `GRAFANA_ADMIN_PASSWORD` secret to the GitHub `production` environment (Slice 18); without it the render step fails. Grafana is reached through an SSH tunnel (`deploy/README.md`).
- Production email: `RESEND_API_KEY` and `EMAIL_FROM` are `production` secrets since 2026-12-06 and were deployed; the human confirms delivery by sending a candidate link to themselves.
- Ask the human: on the VPS, a disk over 90% full makes Loki drop every log without an alert (the four alert rules cover metrics, 5xx, email and latency, not disk). Proposed: a disk-usage alert, which needs a host disk metric the stack does not collect yet (node_exporter would be a new container: memory review first).
- Ask the human (raised at Slice 17 Gate 2, not yet decided): an activated worker carries the candidate's future start date; site assignments cannot start before it and cannot end in the future, so a wrong assignment before day one cannot be ended until the start date passes. Proposed: a small slice that allows ending / removing an assignment that has not started.
- Slice 09, human step: delete the repository-level copies of the runtime and `VPS_*` secrets (keep `SONAR_TOKEN`), see `deploy/README.md` step 6.
- Fix branch `fix/31-roles-scope` (moved out of slice 32, human, 2026-12-18): remove the OAuth scope `roles` from `AuthSetup.cs` and `IdentitySeeder.cs`, at the earliest 14 days after slice 31 is **deployed** (refresh token lifetime). It grants nothing; the browser library still sends the old scope list with every refresh, so dropping it earlier would sign people out.
- Slice 32, before its **deploy** (2026-12-18): every member must set up two-factor at the next sign-in (an authenticator app on their phone), and refresh tokens from before the deploy are refused once, so everyone signs in again; tell the members first. A member who loses phone and recovery codes: `deploy/README.md`, "Reset a member's two-factor sign-in" (`reset-two-factor.sql`, copied by `deploy.yml`) until slice 42.
- Launch checklist items that need technical work but have no slice yet (human decides): alerts that reach a person, and an outside check for downtime and missed backups.

### Facts the next slices depend on

- Slice 32 facts for 33, 34 and 42 (2026-12-18): account pages are Razor Pages under `CoreSuite.Api/Pages/Account` (layout `Pages/Shared/_AccountLayout.cshtml`, styles `AccountStyle.cs`; Caddy routes only `/account/*`, so the account page is `/account/security`); `AccountPageHeaders` gives every `/account` response `no-store` and `no-referrer`. Every member must use two-factor: `TwoFactorSignInManager` (Identity `Security/`) treats two-factor as on for everyone and keeps the security stamp in the half-way cookie; `TokenPrincipalFactory` refuses a user without `TwoFactorEnabled` and compares the stamp (`coresuite_stamp`) on every grant; `ValidationInterval` is zero. A change that must end other sessions updates the stamp, calls `TokenRevoker.RevokeAllAsync` and refreshes the current cookie (`AccountPasswords.FinishAsync`, `AccountTwoFactor`). `identity.audit_logs` (append-only for `coresuite_app`, `AccountAudit.RecordAsync`, `AuditAction`) is the account history; slices 33/34 add actions (and columns only when they need them). Account emails: `AccountEmailChannel` + `AccountEmailWorker` (in memory, fixed texts in `AccountEmailTexts`). Invitations (33) must make the invited member set a password and then set up two-factor on the existing set-up page. Slice 42's administrator reset can follow `deploy/reset-two-factor.sql`. Tests: `OAuthFlow` signs in with a code from `TwoFactorKit`, the authenticator clock is a keyed `TimeProvider` (`AuthenticatorCodes.ClockKey`, `TestClock`); `AccountKit` has the page helpers and `DrainEmailQueueAsync`. E2E: `e2e/support/sign-in.ts`, setup project `auth.setup.ts` saves only the trust cookie; `RateLimiting__SignInsPerMinute` is raised in `docker-compose.e2e.yml`.
- Slice 41 facts (2026-12-18): admin responses never carry full Personal/Health/Pay values; they hold masked text from `Features/SensitiveMask.cs` and provided flags. Full values only through the POST Show endpoints, each writing an `hr.sensitive_views` entry first (`SensitiveViewLog.LogViewAsync`, `AddFileViewAsync` for downloads, `AddPersonalLinkView`). `hr.sensitive_views` is append-only for `coresuite_app` (`GrantAsync(appendOnlyTables)`); 19 tenant tables now. A new admin screen showing a sensitive value must go through a Show endpoint; a new file download of personal files must call `AddFileViewAsync`. Frontend: `useShown` (`features/hr/shared/use-shown.ts`) holds shown values in component state only; `SensitiveViewsLog` on candidate and employee pages for `sensitive_views.read` (Owner). Tests: fake APIs serving the employee or candidate page call `sensitiveReply` (`src/test/sensitive.ts`) first. Watch items in the slice 41 retrospective §3.
- Slice 31 facts for 41 and 33 (2026-12-17): `[RequirePermission(PermissionKey.X)]` per endpoint, enforced in `TenantMiddleware`; handlers ask `ICurrentMember`; the expected permissions per route are hand-written in `PermissionExpectations` (integration tests). Tests: `TenantKit.CreateMemberAsync` / `ChangeRoleAsync`, `FakeMember`; frontend `src/test/roles.ts` (`signInAs`).
- Slice 40 facts for 41 and 35 (2026-12-18): every detail builder takes a `DetailAccess` (`Personal`, `Health`, `Pay`) made from `ICurrentMember`, and responses list the missing groups in `withheld`. `GET documents/{id}/content` is `[AnyMember]`; `DocumentAccess` decides per kind of file. `WithholdingSafetyTests` takes the admin GET routes from the endpoint metadata, so a new one fails until it is covered; it does not cover refusals of changes: a rule that refuses because of a withheld value needs that permission on the endpoint (as activation has, AC-31.26). Partial access is simulated with the test header `X-Test-Without-Permissions`; slice 35 can use real roles and add an E2E spec.
- Slice 40 fact for 35 (audit, 2026-12-18): a custom role with `employees.manage` and `contracts.manage` but not `pay.read` could change an employee's email to its own and send an unsent contract there, which states the pay rate. No system role can. Slice 35 decides.
- Slice 31 facts for 35 (2026-12-17): the dashboard tasks for failed emails and outstanding H&S documents name people, so a custom role with `emails.read` or `hs.read` but not `employees.read` would see those names. The same holds for contracts awaiting signature, contract rows in the recent activity, and the headcount per site. Pages also read pickers of other areas (templates, H&S documents, sites). Slice 35 decides both.
- Slice 37 facts for 31, 33 and 34 (2026-12-17): access is `Tenant.IsOpenOn(now)`; `TenantAccessGuard` answers `tenant_suspended` / `tenant_expired` (members only) and `unavailable` (portal links). `Tenant.Create`, `Activate`, `MarkPastDue`, `Suspend`, `SetExpiry` exist; no endpoint calls them and no history row is written yet (slice 34, AC-34.14, which also needs the row lock or version of AC-34.13). `ITenantDirectory.ListIdsWithAccessAsync` is for background work, `ListIdsAsync` for start-up. Tests change status through `TenantStatusKit`. Frontend: `TenantGate` provides the companies and the current one (`tenant-context.tsx`); changing company is always a page load (`switchTenant`); `src/test/company-access.ts` has the fake companies. Slice 33 decides what an open page shows when the membership itself is removed (`tenant_forbidden` is not handled by the gate). Slice 31: the past-due banner could then be limited to owners. Before the first outside customer: contact details instead of "your CoreSuite provider". Main chunk 474 kB (warning at 500 kB).
- Slice 30 facts for 37, 33 and 34 (2026-12-17): the application connects as `coresuite_app` (`ConnectionStrings:Default`); the owner (`ConnectionStrings:Owner`) is used at start-up only (`SharedKernel/Database/`). Row-level security covers the 18 `hr` tables, not `identity`. A new tenant table needs the `tenant_isolation` policy in its migration; grants run at every start. `TenantConnectionInterceptor` sets `app.tenant_id` on each opened connection. A tenant created at run time (slice 34) gets its email templates from start-up seeding only: that slice must seed them itself, as the application role inside the new tenant's scope. Tests: `OwnerTenantDb()`, `OwnerQueryAsync`, `RowSecurityKit`; all hosts of an `ApiFactory` share one `FieldEncryptionInterceptor` (EF's limit of 20 service providers).
- Slice 39 facts for 30 and 37 (2026-12-17): 18 `hr` tables carry `tenant_id` (shadow property `TenantId`); `document_types` is shared. Foreign keys between them are `(tenant_id, x_id)`. Raw SQL names `tenant_id = {db.RequiredTenantId()}` itself; `TenantSourceRules` (unit tests) scans the source for statements that do not. Portal links get their tenant from the token hash (`Hr/Tenancy/PortalLinkTenants.cs`), a read that runs before any tenant is known: slice 30's row-level security must allow exactly that one. An unknown token gets a placeholder tenant, logged without `tenant.id`. The email worker and the start-up work list tenants through `ITenantDirectory` (SharedKernel, implemented in Identity) and then work inside one tenant at a time (`TenantScope`); `EmailOutboxTurns` gives each at most 100 jobs per turn. Tests: `TenantDb()`, `TenantScenario`, `TenantRoutes` (`docs/rules/03-verification.md`).
- Slice 29 facts for 39, 30 and 37 (2026-12-17): `TenantMiddleware` (`CoreSuite.Api/Tenancy`) runs after `UseAuthorization` and acts on `[TenantAccess(Member)]` endpoints only; `PortalLink` is declared on `PublicControllerBase` but not resolved yet (slice 39). `TenantAccessGuard.CheckAsync(userId, tenantId, ct)` (Identity module) is the one decision. The default tenant's id is `DefaultTenant.Id` (SharedKernel) and a literal in the `AddTenants` migration and in `deploy/restore-admin.sql`. `TenantLogProcessor` adds `tenant.id` to log entries whenever Finbuckle's context holds a tenant, so portal links and emails get it once slice 39 sets one. Tests: `CreateApiClientAsync` sends the header, `TenantKit` creates tenants and members. Frontend: `TenantGate` in `__root.tsx` picks the company once per page load (`staleTime: Infinity` on `/me`, on purpose); `mockUnansweredApi` for loading-state tests; a change in `__root.tsx` needs all of `src/features` in the targeted checks. EF 10 does not translate `Join(...)` followed by `OrderBy` on a record: use query syntax.
- Multi-tenancy facts for Phase 1 of slice 29 (read from the code, 2026-12-16): the api connects to PostgreSQL as the superuser `coresuite`, which ignores row-level security (slice 30). Raw SQL that EF filters cannot cover (`ExecuteSql` / `SqlQuery`): `EmployeeLocks`, `SiteLocks`, `PersonEmails` (advisory lock key), `EmailOutboxQueue` (2), `HsAssignments` (2), `HsLinkService`, `RetryFailedEmails`, `EmailTemplateSeeder`, `EmailFingerprintBackfill`. Tried against PostgreSQL 16 (2026-12-17): EF puts its filter outside a `FromSql`; for a plain `SELECT ... FOR UPDATE` the planner happened to push it inside and no other tenant's row was locked, but that is a planner detail and cannot hold with `LIMIT` (`ClaimDueEmailsAsync`), so the tenant condition goes inside the SQL everywhere. Finbuckle 10.2.2 facts from the same trial: `TenantId` works as a shadow property in composite keys only with `EnforceMultiTenantOnTracking()` in the context constructor; a composite foreign key with a NULL id is allowed and one to another tenant fails with 23503; changing `TenantId` throws; without a tenant a read throws `NullReferenceException` and an insert `MultiTenantException` (a placeholder tenant with an empty id reads nothing); an `Include` carries the filter too. Unique indexes that need the tenant: `ix_sites_name_lower`, `ix_contract_templates_title_lower`, `ux_email_templates_key` (and its `ON CONFLICT (key)`), `ux_employees_email_fingerprint`. Finbuckle: pin an exact 10.x version, raised on purpose, never 11 (human, 2026-12-16). Licence checked in the packages (2026-12-17): 10.2.2 is Apache 2.0 and says "MultiTenant v10 does not" require the maintenance fee; from 10.2.0 the build prints a sponsorship message (information, not a warning). 10.2.2 depends on EF Core 10.0.16, the version used here.

## Environment facts

- Browser E2E recipe: `node scripts/e2e.mjs` from the repo root (stops the local stack only if it runs, isolated `coresuite-e2e` stack, health wait, Playwright with the `.env` admin account, always `down -v` and local restart; about 5 min with a warm Docker cache, run in the foreground with a 10-minute timeout). Standing permission: AGENTS.md §5 gate 4. If the harness kills it for low memory, run the steps it prints (`> ...` lines) as separate foreground calls. Pipeline watch: `node scripts/watch-run.mjs <run-id>` in the background.
- Console language is machine-specific: on the original dev machine `dotnet test` prints its summary in Chinese (`已通过!`, `失败`, `通过`); elsewhere it may be English (`Passed!`, `Failed!`). Check the first run's output and grep for what this machine prints.
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
- Main Session usage for the Slice Retrospective: `node scripts/session-usage.mjs <session id prefix>` (no `/cost` needed); run it for every Main Session of the slice.
