# Slice 39: Tenant data isolation

## Goal
Every business record belongs to exactly one tenant, and every query, portal link and background job works inside one tenant only (PRD §14). Existing data moves to the first tenant with nothing lost. Split from slice 29 at its Gate 1b (human, 2026-12-17); delivered right after it.

## Scope
- A tenant column on 18 of the 19 `hr` tables: `audit_logs`, `candidates`, `candidate_hs_versions`, `contracts`, `contract_signatures`, `contract_templates`, `contract_template_versions`, `documents`, `email_outbox`, `email_templates`, `employees`, `employee_sites`, `hs_acknowledgements`, `hs_documents`, `hs_document_versions`, `hs_inductions`, `hs_links`, `sites`. `document_types` stays a shared lookup.
- Tenant filters on every EF query; a tenant condition inside every raw SQL statement.
- The guard of slice 29 also resolves the tenant for portal links and the email worker.

## Out of scope
Row-level security (slice 30); status, expiry and screens (slice 37); creating a tenant (slice 34); a tenant's own sender address, branding, time zone or encryption key.

## Domain invariants
- A business row has exactly one tenant, set when it is created and never changed.

## Design constraints
- Finbuckle 10.2.2 with its `EntityFrameworkCore` package (slice 29). Tenant ids are text in Finbuckle 10, so the tenant key column is text.
- Portal URLs do not change: the tenant is found from the link's token hash.
- No foreign key from the `hr` tables to `identity.tenants` (human, Gate 1b, 2026-12-17): the module boundary stays, tenants are never deleted, and the guard only passes on ids it has read from `tenants`.

## Acceptance Criteria

Status: **CONFIRMED** (human, Gate 1a of slice 29, 2026-12-17). Criteria moved from slice 29 keep their IDs.

### Migrating existing data
- **AC-29.1** Given a database at the last migration before this slice, holding rows in all 19 `hr` tables, when the new migrations run, then every row of the 18 tables belongs to the default tenant, the row count of every table is unchanged, and every column that existed before keeps its value (compared per table).
- **AC-29.2** After the migrations the tenant column is `NOT NULL` without a default on all 18 tables, so an insert that names no tenant fails. A test reads the list of `hr` tables from the database, so a future table without the column fails it unless it is listed as shared.
- **AC-29.3** Given a migration that fails part way, then that migration rolls back completely, the application does not start, and starting it again after the cause is fixed completes the rest. The Identity and HR modules migrate one after the other, so what the Identity module has already committed stays and does no harm.
- **AC-29.4** Given migrated data, then an encrypted field, an uploaded file and a signed agreement PDF written before the migration are still readable.
- **AC-29.6** Given an empty database, when the application starts, then it ends with the same schema as a migrated one, with the default tenant and its email templates.
- **AC-29.35** Given several tenants and a release that adds an email template, when the application starts, then every tenant has the new template, and no wording a tenant has edited changes.
- **AC-29.39** (added 2026-12-17) The tenant of a saved row cannot be changed: an attempt fails and the row stays as it was.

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
- **AC-29.40** (added 2026-12-17) Given a tenant with a long queue of due emails, then the other tenants' due emails do not wait for all of it: the worker takes at most 100 jobs of one tenant before it turns to the next.

### Operation
- **AC-39.1** Log entries written while handling a portal link or an email carry the tenant id, never its name (the rest of AC-29.37).
- **AC-39.2** Browser: the complete existing E2E suite passes on a new installation.

## Before deploying
A rollback does not revert the database (`deploy/README.md`). Slice 36 must be live: the deploy makes a backup first, and the migration is rehearsed on a restored copy of a production backup. The result goes into the retrospective.

## Approved design (human, Gate 1b of slice 29, 2026-12-17)
List the files again at this slice's start and confirm with the human only what changed.
- **Column**: `tenant_id varchar(64) NOT NULL`, a shadow property through Finbuckle's `IsMultiTenant()`. One `hr` migration, in one transaction: add the column with the default tenant's id as a constant default, then drop the default. `HrDbContext` derives `MultiTenantDbContext` and calls `EnforceMultiTenantOnTracking()` in its constructor.
- **Foreign keys**: all 29 between tenant tables become `(tenant_id, x_id)` to an alternate key `(tenant_id, id)` on the 9 referenced tables (`candidates`, `contracts`, `contract_templates`, `contract_template_versions`, `documents`, `employees`, `hs_documents`, `hs_document_versions`, `sites`).
- **Unique per tenant**: `ix_sites_name_lower`, `ix_contract_templates_title_lower`, `ux_email_templates_key` (and its `ON CONFLICT`), `ux_employees_email_fingerprint`. Token hashes and storage keys stay unique across the installation. The advisory lock key of `PersonEmails` includes the tenant.
- **Raw SQL**: every `FromSql` / `SqlQuery` / `ExecuteSql` on a tenant table names `tenant_id` itself; a test scans the sources. `IgnoreQueryFilters` only in the named places of AC-29.21.
- **Portal links**: the middleware of slice 29 looks the token hash up in `candidates` and `hs_links` (a bypass, in a DI scope of its own, because a context binds its tenant when it is created) and sets the tenant. An unknown token gets a placeholder tenant that owns nothing, so the handlers answer `404` as today.
- **Email worker**: lists the tenants with due jobs, then takes turns of at most one batch of 100 per tenant, each in its own scope; a tenant whose turn fails is skipped until the next tick.
- **Start-up**: `EmailTemplateSeeder` runs for every tenant; `EmailFingerprintBackfill` compares employees inside a tenant only.
- **Tests**: 44 integration test files use `HrDbContext` directly and about 60 statements are raw SQL; a factory helper opens a scope in the default tenant.
- Update `docs/rules/01`, `03` and `05` with the data rules. `deploy/backup.sh` reads `hr.documents.storage_key` and is not affected.
