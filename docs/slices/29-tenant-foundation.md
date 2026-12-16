# Slice 29: Tenant foundation

## Goal
Every business record belongs to exactly one tenant (a customer company), and every request, portal link and background job works inside one tenant only (PRD §14). The existing business becomes the first tenant with nothing lost and no change in daily use.

## Scope
- `Tenant` (name) and `TenantMember` (user to tenant, many to many) in the Identity module. Users stay global.
- One default tenant, named "A Company" (human, 2026-12-16); all existing HR data and every existing administrator move into it.
- A tenant column on 18 of the 19 `hr` tables: `audit_logs`, `candidates`, `candidate_hs_versions`, `contracts`, `contract_signatures`, `contract_templates`, `contract_template_versions`, `documents`, `email_outbox`, `email_templates`, `employees`, `employee_sites`, `hs_acknowledgements`, `hs_documents`, `hs_document_versions`, `hs_inductions`, `hs_links`, `sites`. `document_types` stays a shared lookup.
- One central `TenantAccessGuard` that resolves the tenant for signed-in requests, portal links and the email worker. Slice 37 adds the status check to the same guard.
- Tenant filters on every EF query; a tenant condition inside every raw SQL statement.
- UI: the API client sends the user's tenant. Nothing else changes on screen.

## Out of scope
Row-level security (slice 30); tenant status, expiry, banner, blocked pages and the switcher (slice 37); roles and permissions (slice 31, the single `Admin` policy stays until then); creating or renaming a tenant (slice 34); billing; subdomains or custom domains; a tenant's own sender address, branding, time zone or encryption key.

## Domain invariants
- A business row has exactly one tenant, set when it is created and never changed.
- A tenant is never deleted.

## Design constraints (human, 2026-12-16)
- `Finbuckle.MultiTenant` from NuGet, with its `AspNetCore` and `EntityFrameworkCore` companion packages, all pinned to the same exact 10.x version. The pin is raised on purpose, for example for a security fix, and stays below 11: v11 requires accepting a maintenance-fee agreement and needs a new human decision.
- Tenant ids are text in Finbuckle 10, so the tenant key column is text. Its filter does not cover rows loaded through `Include`.
- The tenant of a signed-in request is a request header checked against membership on every request, not a token claim, so switching is immediate and a removed member loses access at once.
- Portal URLs do not change: the tenant is found from the link's token hash.

## Acceptance Criteria

Status: **DRAFT** (2026-12-16; the roadmap and the rules marked "default" are approved, the criteria wait for Gate 1a). Tenant status, expiry and the switcher moved to slice 37 with their criteria and IDs (split approved by the human, 2026-12-16).

### Migrating existing data
- **AC-29.1** Given a database at the last migration before this slice, holding rows in all 19 `hr` tables, when the new migrations run, then every row of the 18 tables belongs to the default tenant, the row count of every table is unchanged, and every column that existed before keeps its value (compared per table).
- **AC-29.2** After the migrations the tenant column is `NOT NULL` without a default on all 18 tables, so an insert that names no tenant fails. A test reads the list of `hr` tables from the database, so a future table without the column fails it unless it is listed as shared.
- **AC-29.3** Given a migration that fails part way, then that migration rolls back completely, the application does not start, and starting it again after the cause is fixed completes the rest. The Identity and HR modules migrate one after the other, so what the Identity module has already committed stays and does no harm.
- **AC-29.4** Given migrated data, then an encrypted field, an uploaded file and a signed agreement PDF written before the migration are still readable.
- **AC-29.5** Every existing user with the `Admin` role is a member of the default tenant. On a new installation the `ADMIN_EMAIL` account is. Restarting the application creates no second tenant or membership.
- **AC-29.34** These rights are given once, at first set-up. Given the `ADMIN_EMAIL` account has lost its membership or its administrator right, when the application restarts, then it does not get it back (today every start grants the `Admin` role again).
- **AC-29.6** Given an empty database, when the application starts, then it ends with the same schema as a migrated one, with the default tenant and its email templates.
- **AC-29.35** Given several tenants and a release that adds an email template, when the application starts, then every tenant has the new template, and no wording a tenant has edited changes.

### Resolving the tenant
- **AC-29.7** Given a member of a tenant who names that tenant, when they call an admin endpoint, then it works as before and sees that tenant only.
- **AC-29.8** Given a signed-in user who names no tenant, then `403` with reason `tenant_required`. Given an unknown tenant or one they do not belong to, then `403` with reason `tenant_forbidden`, identical in both cases.
- **AC-29.9** `GET /api/admin/me` works without a tenant and lists the user's tenants (id and name) and no others.
- **AC-29.10** Given a member whose membership is removed, then their next request for that tenant is `403` `tenant_forbidden`, with the same access token.
- **AC-29.11** Not signed in stays `401`, whatever tenant is named. The health check, sign-in and token endpoints need no tenant.

### Isolation between tenants
Tests create tenants A and B with the same kinds of records; no screen or endpoint can create a second tenant yet.
- **AC-29.15** Given a user of A, then every admin list, count, dashboard figure and history shows rows of A only.
- **AC-29.16** Given the id of any record of B (candidate, employee, contract, template, site, assignment, H&S document, uploaded document, outbox job), when a user of A reads, changes or downloads it, then `404`, the same as for an id that does not exist, and nothing of B changes. The test covers every admin route that takes an id and fails when a new one is not covered.
- **AC-29.17** Given a request of A that names a record of B in its body (a site to assign, employees for an H&S document, a contract template), then it is refused as if that record did not exist, and no row links the two tenants.
- **AC-29.36** The database itself refuses a row of A that references a record of B: every foreign key between two tenant tables includes the tenant. A test reads the foreign keys from the database and fails for one that does not. (Foreign-key checks ignore row-level security, so slice 30 cannot catch this.)
- **AC-29.18** Site names, contract template titles and email template keys are unique per tenant: A and B can each have a site called "Auckland"; a duplicate inside one tenant is still `409`.
- **AC-29.19** Given a person employed in B, when A creates, activates or edits someone with the same email, then it succeeds as if B did not exist, and neither tenant gets any hint of the other (default). Inside one tenant the rules of slice 26 are unchanged.
- **AC-29.20** An update or bulk action in A never changes, locks or waits for a row of B. This covers every raw SQL statement: row locks, H&S assign to all, retry all failed emails, link emails and assignment ends.
- **AC-29.21** Bypassing the tenant filter is possible only in a short list of named places (token lookup, start-up work); an architecture test fails when it appears anywhere else.

### Portal links
- **AC-29.22** Given a candidate link and an H&S link issued before the migration, when they are opened after it, then they work at the same URL with the same expiry, through to the end of the journey.
- **AC-29.23** Given links of tenants A and B, then each link shows and changes its own tenant's data only: its own agreement, H&S versions, documents and emails. A document or version id of B under a link of A is `404`.
- **AC-29.24** Rows written through a portal link (documents, signatures, history, outbox jobs) belong to the tenant of the link. A tenant header sent to a public endpoint is ignored.
- **AC-29.25** An unknown token is still `404` and says nothing about tenants.

### Background email
- **AC-29.28** The worker handles each tenant separately: every email uses its own tenant's templates and data, and a failure in one tenant does not stop the others.

### Operation
- **AC-29.37** Log entries written while handling a tenant's request, portal link or email carry the tenant id, never its name.

### Screens
- **AC-29.30** The existing users work as before: the application uses their tenant without asking.
- **AC-29.33** Browser: the complete existing E2E suite passes against the migrated application.

## Before deploying
A rollback does not revert the database (`deploy/README.md`). Slice 36 must be live: the deploy makes a backup first, and the migration is rehearsed on a restored copy of a production backup. The result goes into the retrospective.

## Notes for Phase 1
- This slice still touches many files. List them at Gate 1b (`docs/rules/01-backend-dotnet.md` §2) and say if it is too large to review in one sitting.
- Decide at Gate 1b whether the `hr` tables get a foreign key to the tenants table of the Identity module (module boundary rule) or rely on tenants never being deleted.
- Update `docs/rules/01`, `03` and `05` with the tenancy rules in the same slice.
