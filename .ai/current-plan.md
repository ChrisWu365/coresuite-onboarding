# Plan: Slice 05 H&S documents and acknowledgements (APPROVED by the human 2026-12-05)

Slice doc and ACs (CONFIRMED, AC-05.19 / 05.20 added at Gate 1b): `docs/slices/05-hs-acknowledgements.md`. Durable conventions: `docs/rules/01`-`05` (copy patterns from `05-golden-sample.md`; state machine pattern from `Contracts/Contract.cs`; token pattern from `Candidates/CandidateToken.cs` and `Features/CandidatePortal/PortalAccess.cs`). Previous archives (records only): `docs/plans/2026-12-05-slice-04-contracts.md` and older.

## Approved decisions (Human Gate 1b, 2026-12-05; all three recommended defaults)
1. **Employee eligibility**: `LifecycleStatus` has only `OnboardingInProgress`. Eligibility (assign, assign-all, retarget on publish, link not locked) uses an allowed-status set (`OnboardingInProgress`; `Active` joins in Slice 06). The exclusion / lock tests for `OffboardingInProgress` / `Inactive` (AC-05.8, AC-05.15 locked part) are added in Slice 06. No enum values are added now.
2. **AC-05.19 (new)**: admin deactivates / reactivates an H&S document; while inactive, assign and publish return `409`, existing rows stay as they are.
3. **AC-05.20 (new)**: a `Pending` row whose version is older than the document's current version is superseded: hidden from the employee portal, acknowledging it returns `409 superseded`, the admin's employee view shows it as "Superseded" (computed, not stored).
4. **Email**: the existing `IEmailSender` (SharedKernel), sent sequentially **after** the commit; a failure never undoes the assignment, the response marks that employee "email not sent". Accepted trade-off: with SMTP down (10 s timeout) a large assign-all is slow; an outbox would need a background worker (AGENTS.md defaults).

## Design

### Tables
- `hs_documents` (migration `AddHsDocuments`, cycle 1): `id uuid PK (v7)`, `title varchar(200)`, `description varchar(2000) null`, `is_mandatory bool`, `is_active bool`, `current_version int` (starts 1), `current_document_id uuid FK documents`, `AuditableEntity` columns.
- `hs_document_versions` (cycle 1): `id`, `hs_document_id FK`, `version int`, `document_id FK documents`, `published_at timestamptz`; unique `(hs_document_id, version)` (AC-05.4); keeps every version's PDF downloadable (AC-05.2).
- `hs_acknowledgements` (cycle 2): `id`, `employee_id FK`, `hs_document_id FK`, `document_version int`, `status varchar(20)` by name (`Pending`, `Acknowledged`), `assigned_at`, `acknowledged_at null`, `acknowledged_by_user_id null`; unique `(employee_id, hs_document_id, document_version)` (AC-05.7); check: `Acknowledged` => `acknowledged_at` not null.
- `hs_links` (cycle 3): one row per employee: `employee_id PK/FK`, `token_hash char(64) unique`, `expires_at timestamptz` (7 days, like `Candidate.TokenLifetime`); regenerating overwrites (old link invalid).
- PDFs are `documents` rows of type `DocumentTypeIds.HsDocs` with no candidate and no employee owner (`Document.ForHsDocument` factory).

### State machine
`HsAcknowledgement` uses `Stateless`: `Pending --Acknowledge--> Acknowledged` (final). Upload / publish never fires it (AC-05.5).

### Endpoints
Admin (`/api/admin/...`, 401/403 otherwise): `GET hs-documents` (list; counts from cycle 2), `GET hs-documents/{id}` (detail + version history), `POST hs-documents` (multipart `title`, `description?`, `isMandatory`, `file`; v1), `POST hs-documents/{id}/versions` (multipart `file`), `POST hs-documents/{id}/active` (`{ isActive }`), `POST hs-documents/{id}/assignments` (`{ employeeIds[] }` or `{ all: true }`, cycle 2), `GET employees/{id}/hs-acknowledgements` (cycle 2), `POST employees/{id}/hs-link` (cycle 3). PDF download: the existing `GET /api/admin/documents/{id}/content`.
Public (cycle 3, `PublicControllerBase`, rate-limited, by token hash only): `GET /api/public/hs/{token}`, `GET /api/public/hs/{token}/acknowledgements/{ackId}/content`, `POST /api/public/hs/{token}/acknowledgements/{ackId}` (idempotent).

### Concurrency
Publish and assign: employee rows `FOR SHARE` in id order first (lock order employee -> document), then the H&S document row `FOR UPDATE`; publishes serialise (versions n+1, n+2) and an assign cannot miss a concurrent publish. Acknowledge: acknowledgement row `FOR UPDATE`. Every new `Lock*Async` gets a lock test with mutation evidence (`03-verification.md` §3).

## Cycles
1. **DONE (merged 2026-12-05): `feat/hs-1-documents`**: H&S documents and versions, migration `20261205050720_AddHsDocuments`, upload / publish / set active / list / detail, admin list and detail pages. ACs: 05.1, 05.2, 05.3, 05.4, 05.16 (these endpoints), 05.18 (without counts), 05.19 (publish part). Record: `docs/quality/cycles/2026-12-05-feat-hs-1-documents.md`. It was 28 production files; at Gate 2 the human approved splitting cycles 2 and 3 into backend and frontend review cycles.
2. **CURRENT: `feat/hs-2a-assign-api`** (backend only, about 10 production files; draft detail below, confirm at Human Gate 1b): `HsAcknowledgement` entity with `Stateless` (`Pending --Acknowledge--> Acknowledged`; no acknowledge endpoint yet, only unit tests of the machine), table `hs_acknowledgements` (migration `AddHsAcknowledgements`), `POST /api/admin/hs-documents/{id}/assignments` (`{ employeeIds[] }` or `{ all: true }`; 404 unknown document, 409 inactive, 400 empty / unknown employee ids or both forms; idempotent via the unique index: skip rows that exist), retarget on publish (inside `PublishHsVersion`, same transaction: every employee holding any row for the document and still eligible gets a `Pending` row for the new version), pending / acknowledged counts for the current version on list and detail responses, `GET /api/admin/employees/{id}/hs-acknowledgements` (document title, version, status, `isSuperseded` computed, assignedAt, acknowledgedAt; 404 unknown employee). Locks: employees `FOR SHARE` in id order, then the H&S document `FOR UPDATE` (new `Lock*` call sites need lock tests with mutation evidence). Audit: `HsAssigned` per employee (entity `Employee`, detail = document id and version, no personal data). No email yet (cycle 3a). ACs: 05.5, 05.6, 05.7, 05.8 (eligible part), 05.9, 05.10, 05.14, 05.18 (counts), 05.19 (assign 409), 05.20 (computed flag).
3. `feat/hs-2b-assign-ui`: assign dialog (select employees or all) on the H&S detail page, counts on the list / detail, H&S section on the employee page (AC-05.17, "Superseded" display), Pacific/Auckland dates.
4. `feat/hs-3a-link-api`: `hs_links`, token, email after commit (assign and publish responses report "email not sent" per employee), regenerate endpoint, public API. ACs 05.11, 05.11a (API), 05.12, 05.13, 05.15, 05.20 (409).
5. `feat/hs-3b-link-ui`: link regenerate panel on the employee page, portal page `/hs/$token`, E2E journey. ACs 05.11 (UI), 05.11a, 05.12 (UI).

## Notes from cycle 1 (read before cycle 2a)
- Code: `HsDocuments/HsDocument.cs` (`Create`, `PublishVersion` requiring `IsActive`, `Deactivate` / `Reactivate`), `HsDocumentVersion.cs`, `HsDocumentConfiguration.cs` (`UniqueVersionIndex`), `HsDocumentLocks.cs` (`LockHsDocumentByIdAsync`, `FOR UPDATE`), `Features/HsDocuments/*` (one folder per endpoint, `HsDocumentResponses.cs`, `HsDocumentQueries.cs`), `Document.ForHsDocument`, `AuditLog.AddHsDocumentAction` / `HsDocumentAuditActions`.
- `PublishHsVersion` catches the unique-index violation outside `StoreAndCommitAsync` (the helper already deleted the file). Create / publish / set-active return `HsDocumentResponse`; only `GET {id}` returns versions. A no-op set-active writes no audit row.
- Tests: `HsDocumentKit.cs` (integration helpers), lock tests hold `FOR KEY SHARE` in `HsDocumentConcurrencyTests.cs`. Frontend: `src/features/hr/hs-documents/*`, keys `hsDocumentsQueryKey` / `hsDocumentDetailKey`, fixtures in `hs-document-fixtures.ts`.

## Open items
- Record the merge run of `feat/hs-1-documents` in `docs/quality/cycles/2026-12-05-feat-hs-1-documents.md` and its README row (run id added below once known).
- Slice 06 (lifecycle): `04-domain-rules.md` requires `Stateless` for `Employee.LifecycleStatus` (`Employee.cs` has none yet); add `Active` to `Contract.StatusesAllowingNewContract` (AC-04.1) and AC-04.3's HTTP test of the 409 `employee_not_eligible` path of `CreateContractHandler` (audit finding F5 of Slice 04 cycle 1).
- Known flaky (unrelated, not fixed): `employee-form-sheet.test.tsx` "ignores Escape and the overlay until the request has finished" failed once and passed on re-run (Slice 04 cycle 2).
- Auditor brief: ask `code-auditor` to check `03-verification.md` §3 lock-test coverage and mutation evidence for every new `Lock*Async` call (missed in Slice 04 cycle 3).

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done) → ~~robustness cycle~~ (done, `docs/plans/2026-12-04-robustness.md`) → ~~gates cycle~~ (done, `docs/plans/2026-12-04-gates.md`) → ~~architecture cycle~~ (done, `docs/plans/2026-12-04-architecture.md`) → ~~docs cycle~~ (done, `docs/plans/2026-12-05-docs.md`) → ~~Slice 04~~ (done, `docs/plans/2026-12-05-slice-04-contracts.md`) → **Slice 05** (`docs/slices/05-hs-acknowledgements.md`) → Slice 06 (`docs/slices/06-lifecycle-offboarding-dashboard.md`). Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

## Environment facts

- Frontend gates: `npm run lint && npm run type-check && npm run test && npm run build` (lint is type-aware, ~25 s). Since gates cycle 1 (LF working trees) `npm run build` no longer leaves a line-ending diff in `src/routeTree.gen.ts`; a real diff there is now a CI failure.
- Boundary rule: `frontend/eslint.config.js` (`eslint-plugin-boundaries`); fix violations by moving code to `features/<module>/shared/` or `src/api/`, never by exceptions. Cross-feature composition happens in route files (render prop pattern, see `routes/employees/$employeeId.tsx`).
- Browser E2E recipe: `node scripts/e2e.mjs` from the repo root (stops the local stack only if it runs, isolated `coresuite-e2e` stack, health wait, Playwright with the `.env` admin account, always `down -v` and local restart; about 5 min with a warm Docker cache, run in the foreground with a 10-minute timeout). Standing permission: AGENTS.md §5 gate 4. If the harness kills it for low memory, run the steps it prints (`> ...` lines) as separate foreground calls. Pipeline watch: `node scripts/watch-run.mjs <run-id>` in the background.
- Console language is machine-specific: on the original dev machine `dotnet test` prints its summary in Chinese (`已通过!`, `失败`, `通过`); elsewhere it may be English (`Passed!`, `Failed!`). Check the first run's output and grep for what this machine prints.
- SonarCloud PR analysis still needs the project rebound to this repository (push-to-main analysis works).
- If the `sonar` job fails with HTTP 500s / `ce/submit` or CE-task `FAILED` errors (or `api/ce/task` says "Project doesn't exist"), suspect lost SonarCloud user permissions on the project first (happened 2026-12-04; the human re-granted them in the SonarCloud UI), not an outage.
- Main Session usage: before handing over at the end of a cycle, run `node scripts/session-usage.mjs <current session id prefix>` for the quality record's `Main | orchestrator` row (no `/cost` needed). When one session spans several cycles, subtract the previous cycle's figures.
- Data key rotation (none exists yet) must also recompute every `*_fingerprint` column: the backfill only fills NULLs (audit finding F4 of cycle 3b).
- E2E verifies the forwarded-headers trust behind Caddy (sign-in / sign-out need the forwarded scheme); run it whenever `ForwardedHeadersSetup`, `AuthSetup` or the Caddyfile changes.
- **IPv6 guard**: the site is IPv4 only (no AAAA record, Docker defaults, no `/etc/docker/daemon.json` on the VM). The compose network has no IPv6, so if an AAAA record is ever added, Docker's userland proxy would present every IPv6 visitor as the gateway address and they would share one rate-limit budget. Before adding an AAAA record, enable IPv6 on the compose network and repeat the PC + phone rate-limit test.
- `dotnet ef` failing with a `ResolvePackageAssets` NullReferenceException: run `dotnet restore backend/CoreSuite.slnx --force` (Slice 05 cycle 1).
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
- Analyzer measurement recipe: `dotnet build backend/CoreSuite.slnx --no-incremental -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true -p:TreatWarningsAsErrors=false`, then deduplicate `file(line,col): warning ID` (the console summary repeats every warning). Building with `GenerateDocumentationFile=true` rewrites `openapi.json`: restore it after a measurement.
