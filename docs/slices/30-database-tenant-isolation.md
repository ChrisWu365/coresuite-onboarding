# Slice 30: Tenant isolation in the database

## Goal
PostgreSQL itself refuses to show or write another tenant's rows, so a query that forgets its tenant condition returns nothing instead of leaking data (PRD §14).

## Scope
- A restricted database role for the running application. Today it connects as `coresuite`, a superuser, which ignores row-level security.
- Row-level security on the 18 tenant tables of `hr`, for reading and writing.
- The current tenant is set on every database connection before use.
- Migrations and start-up work keep using the owner role.
- The new database password is a managed deployment secret (slice 09 pattern).

## Out of scope
Row-level security on the `identity` schema (membership is read before a tenant is known, so those tables rely on the guard and on filters); a schema or database per tenant; encryption keys per tenant; any change a user can see.

## Domain invariants
- No tenant set means no rows: the database fails closed.
- Row-level security does not cover foreign-key checks; the tenant in every foreign key does (AC-29.36).
- The running application never uses a superuser, table-owner or `BYPASSRLS` connection after start-up.

## Acceptance Criteria

Status: **CONFIRMED** (human, Gate 1a, 2026-12-17).

### Isolation
- **AC-30.1** Given the application role and tenant A set, when raw SQL without any tenant condition reads each of the 18 tables, then only rows of A come back.
- **AC-30.2** Given tenant A set, when SQL inserts a row for B, or updates or deletes a row of B, then the insert fails and the update or delete affects no row.
- **AC-30.3** Given no tenant set, then every tenant table reads as empty and refuses inserts. An empty tenant id (the placeholder of an unknown portal link) counts as no tenant.
- **AC-30.4** A test reads the list of `hr` tables from the database: one without row-level security and a policy fails it unless it is listed as shared.
- **AC-30.5** Given a pooled connection used for A, when the next request uses it for B or for no tenant, then nothing of A is visible. A test with many parallel requests of two tenants proves it.

### Roles
- **AC-30.6** The application role is not a superuser, owns no table, has no `BYPASSRLS`, and cannot create or alter tables.
- **AC-30.7** Given the application is configured with a superuser, a `BYPASSRLS` role or the owner of the tables for its normal work, then it refuses to start, in every environment, with a message naming the setting, not its value.
- **AC-30.8** Migrations, role creation and seeding run at start-up with the owner role, on a new database and on an existing one, and can be repeated safely. A table added by a later migration is usable by the application role without manual SQL.

### Nothing else changes
- **AC-30.9** Portal links still work: finding the tenant of a token needs no tenant, returns only the tenant id, and gives nothing for an unknown token.
- **AC-30.10** The email worker still sends for every tenant.
- **AC-30.11** All isolation tests of slices 29 and 39 and the complete E2E suite pass with the restricted role. In the integration tests the application runs as that role, not as a superuser.

### Deployment
- **AC-30.12** Without the new secret, the render step of the deploy fails before anything changes on the server. Its value never appears in a log.
- **AC-30.13** Given the existing server, when this version is deployed, then the role is created on the existing database without manual SQL.
- **AC-30.14** (added 2026-12-17) Given the application role's password is changed in the secret, when the next deploy runs, then the application connects with the new one and the old one no longer works.

### Backup and restore
- **AC-30.15** (added 2026-12-17) A backup still holds the rows of every tenant.
- **AC-30.16** (added 2026-12-17) Given a server where the application role does not exist yet, when a backup made before or after this slice is restored with `restore.sh`, then the restore succeeds and the application starts with the restricted role and row-level security in force. (`pg_dump` does not save roles, so a grant in the dump would stop the restore.)

### Added at Gate 1b (human, 2026-12-17)
- **AC-30.17** The deploy is refused before anything changes on the server if `POSTGRES_APP_PASSWORD` equals `POSTGRES_PASSWORD` or contains `;`. The message names the secret, not its value.
- **AC-30.18** After start-up the application has no open connection as the owner.

## Decisions at Gate 1a (human, 2026-12-17: all defaults accepted)
1. May this slice add one required secret, the application role's database password (`POSTGRES_APP_PASSWORD`)? Default: yes.
2. May migrations keep running inside the api container at start-up, so that the container also holds the owner password? Default: yes.
3. Should a redeploy be able to change the new password (AC-30.14)? Default: yes.
4. Should the application refuse an unsafe database role in every environment, not only in Production (AC-30.7)? Default: yes.
