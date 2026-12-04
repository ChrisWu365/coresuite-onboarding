# Plan: Slice 04 employment contracts (APPROVED by the human 2026-12-05)

Slice doc and ACs (CONFIRMED): `docs/slices/04-employment-contracts.md`. Durable conventions: `docs/rules/01`-`05` (copy patterns from `05-golden-sample.md`; state machine pattern from `Candidates/Candidate.cs`). Previous archives (records only): `docs/plans/2026-12-05-docs.md` and older.

## Approved decisions (Human Gate 1, 2026-12-05; the three questions were approved with the recommended defaults)
1. **Employee status guard**: `LifecycleStatus` has only `OnboardingInProgress`. Contract creation uses an allowed-status set (`OnboardingInProgress`; `Active` joins when Slice 06 adds it). AC-04.3's `409` test is added in Slice 06, when `OffboardingInProgress` / `Inactive` exist. No enum values are added now.
2. **Email**: extend the existing `IEmailSender` (SharedKernel) with an optional PDF attachment instead of a new `IEmailService`.
3. **Sign-by date**: stored as `expires_on date null` (property `ExpiresOn`, `DateOnly`). Expired when `WorkCalendar.Today(now) > ExpiresOn` and status is `Sent`. No `ExpiresOn` = never expires.
4. **Send concurrency (AC-04.19)**: `FOR UPDATE` on the contract row, send the email while holding the lock (SMTP timeout 10 s), then save + commit. A failed send rolls back (AC-04.7). Accepted residual risk: email sent but commit fails → employee got the email, status stays `ReadyToSend`, a resend duplicates it (an outbox would need a background worker, ruled out by AGENTS.md defaults).
5. **Human Gate 2 of cycle 1 (2026-12-05)**: status name stays the domain term `Signed`; CA1720 ("identifier contains type name") is a false positive on it and the human approved exactly one targeted `[SuppressMessage("Naming", "CA1720", Justification = ...)]` on `ContractStatus.Signed` (no project-wide or `.editorconfig` change). Routes keep the `/api/admin/...` prefix of `AdminControllerBase`. `Send` rejects an `expiresOn` not after NZ today (AC-04.6), kept.
6. **No `xmin`** for contracts: no long-lived edit form (title not editable); every action is a guarded transition under a row lock.

## Design

### Table `contracts` (migration `AddContracts`)
`id uuid PK (v7)`, `employee_id uuid FK employees not null`, `title varchar(200) not null`, `status varchar(20) not null` (by name), `unsigned_document_id uuid FK documents not null`, `signed_document_id uuid FK documents null`, `sent_at timestamptz null`, `signed_at timestamptz null`, `expires_on date null`, plus `AuditableEntity` columns. Index `(employee_id, created_at desc)`. Check constraint: `status = 'Signed'` ⇒ `signed_document_id` and `signed_at` not null. PDFs are `documents` rows owned by the employee (`DocumentTypeIds.EmploymentContracts` / `SignedContracts`), so they also appear in the employee's document list.

### State machine (`Stateless`, on `Contract`; `ContractStatus` enum Draft, ReadyToSend, Sent, Signed, Cancelled, Expired)
- `Draft` --Ready--> `ReadyToSend` (no MVP endpoint uses `Draft`; a contract is created directly in `ReadyToSend`)
- `ReadyToSend` --Send [UnsignedDocumentId set]--> `Sent` (stamps `SentAt`, sets `ExpiresOn`)
- `Sent` --Sign [SignedDocumentId set]--> `Signed` (final; stamps `SignedAt`)
- `ReadyToSend` / `Sent` --Cancel--> `Cancelled` (final)
- `Sent` --Expire [ExpiresOn < NZ today]--> `Expired` (final)
- Lazy expiry: reads return `EffectiveStatus(today)`; any write on a lapsed contract fires `Expire` first, writes `ContractExpired` audit, commits that, then returns `409`.
- Every transition writes `AuditLog` (entity `Contract`, entity id = contract id, from/to status) in the same save. Actions: `ContractCreated`, `ContractSent`, `ContractSigned`, `ContractCancelled`, `ContractExpired`.

### Endpoints (admin only; 401/403 otherwise)
| Method | Route | Body | Result |
|---|---|---|---|
| GET | `/api/admin/employees/{id}/contracts` | none | `ContractResponse[]` newest first; 404 unknown employee |
| POST | `/api/admin/employees/{id}/contracts` | multipart `title`, `file` | 201 `ContractResponse`; 400 / 404 / 409 |
| POST | `/api/admin/contracts/{id}/send` | `{ expiresOn?: date }` | 200 / 404 / 409 / 502 |
| POST | `/api/admin/contracts/{id}/signed` | multipart `file` | 200 / 404 / 409 |
| POST | `/api/admin/contracts/{id}/cancel` | none | 200 / 404 / 409 |
| GET | `/api/admin/documents/{id}/content` | existing | PDF download (AC-04.17) |

`ContractResponse`: `id`, `employeeId`, `title`, `status` (effective), `unsignedDocument` and `signedDocument` (`DocumentResponse`, signed nullable), `sentAt`, `signedAt`, `expiresOn`, `createdAt`.

## Cycles
1. **DONE (merged 2026-12-05): `feat/contracts-1-create`**: entity + full state machine, migration `20261204222717_AddContracts`, create / list / cancel, contracts section on the employee page. ACs: 04.1, 04.2, 04.4, 04.5, 04.9, 04.12, 04.14, 04.16, 04.17, 04.18 (create / list / cancel). Record: `docs/quality/cycles/2026-12-05-feat-contracts-1-create.md`.
2. **CURRENT: `feat/contracts-2-send`**:
   - Backend: `IEmailSender` gets an optional PDF attachment (`SmtpEmailSender` builds a multipart MIME message; existing plain-text callers unchanged). `POST /api/admin/contracts/{id}/send` (`{ expiresOn?: date }`) under the contract row lock, email sent while the lock is held (decision 4); 502 with a readable message on email failure and nothing changed (AC-04.7).
   - Lazy expiry on write for send AND cancel: fire `Expire`, write `ContractExpired`, commit, then 409. **Includes audit finding F3 of cycle 1**: a lapsed `Sent` contract must not be cancellable; integration test required.
   - Frontend: send dialog on the employee page (optional sign-by date; server field / 409 / 502 errors), "Send" only for `ReadyToSend`.
   - Tests replace `IEmailSender` with a fake that counts calls and can be told to throw.
   - ACs: 04.6, 04.7, 04.8, 04.15, 04.18 (send), 04.19 (concurrent send + cancel: one wins, at most one email). Size: about 10 production files; separate backend and frontend delegations.
3. `feat/contracts-3-signed`: signed upload endpoint (`POST /api/admin/contracts/{id}/signed`, reuse `PdfFile()` and `DocumentFileCommit`, no orphan file on 409) + dialog, E2E journey (upload, send, sign, download). ACs: 04.10, 04.11, 04.13, 04.18 (signed).

## Notes from cycle 1 (read before cycle 2)
- Code: `Contracts/Contract.cs` (state machine, `EffectiveStatus(today)`, `IsAllowedFor`), `Contracts/ContractLocks.cs` (`LockContractByIdAsync`), `Features/Contracts/*` (`ContractsController`, `ContractResponse.cs` with `ContractErrors` and `ContractQueries`), `Auditing/AuditLog.cs` (`AddContractTransition`, `ContractAuditActions`; the sign action constant is `ContractAuditActions.ContractSigned`). Frontend: `frontend/src/features/hr/contracts/*`, composed in `src/routes/employees/$employeeId.tsx`.
- `ContractStatus.Signed` carries the one human-approved `[SuppressMessage]` for CA1720. Any other CA1720 hit is renamed or raised with the human, never suppressed.
- Integration tests reach statuses only through the entity: `ContractKit.MoveToAsync(status, contractId)` loads, fires the transitions, saves; never raw SQL for `status` (audit finding F1 of cycle 1). Expired: `Send(now - 3 days, NZ yesterday)` then `Expire(NZ today)`.
- `employeeDetailKey` lives in `frontend/src/api/query-keys.ts`; invalidate it whenever a contract action adds a document (signed upload in cycle 3).
- `dotnet-ef` 10.0.15 lives in a scratchpad `eftool` directory, not globally (search the Claude temp folder for `dotnet-ef.exe`; reinstall as a local tool path if gone).
- Cycle 1 was 29 production files; keep cycle 2 near 10.

## Open items
- **Pipeline of Slice 04 cycle 1**: the merge run result goes into `docs/quality/cycles/2026-12-05-feat-contracts-1-create.md` (Pipeline row) and its README index row (both say pending); check `gh run list --branch main --limit 1` first.
- `04-domain-rules.md` requires `Stateless` for `Employee.LifecycleStatus`; `Employee.cs` has none yet. Address in Slice 06 (lifecycle), together with AC-04.3's test: an HTTP test of the 409 `employee_not_eligible` path of `CreateContractHandler` (audit finding F5 of cycle 1) and adding `Active` to `Contract.StatusesAllowingNewContract` (AC-04.1).

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done) → ~~robustness cycle~~ (done, `docs/plans/2026-12-04-robustness.md`) → ~~gates cycle~~ (done, `docs/plans/2026-12-04-gates.md`) → ~~architecture cycle~~ (done, `docs/plans/2026-12-04-architecture.md`) → ~~docs cycle~~ (done, `docs/plans/2026-12-05-docs.md`) → **Slice 04 (in progress)** (promote conventions to `docs/rules/`, fix drifted rule text, `05-golden-sample.md`, AGENTS.md step 7a). Optimistic concurrency (`xmin`) applies from Slice 04 on for long-lived edit forms. Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

## Environment facts

- Frontend gates: `npm run lint && npm run type-check && npm run test && npm run build` (lint is type-aware, ~25 s). Since gates cycle 1 (LF working trees) `npm run build` no longer leaves a line-ending diff in `src/routeTree.gen.ts`; a real diff there is now a CI failure.
- Boundary rule: `frontend/eslint.config.js` (`eslint-plugin-boundaries`); fix violations by moving code to `features/<module>/shared/` or `src/api/`, never by exceptions. Cross-feature composition happens in route files (render prop pattern, see `routes/employees/$employeeId.tsx`).
- Browser E2E recipe: stop the human's stack (`docker compose -p human-resource-management stop`), `docker compose -p coresuite-e2e up -d --build`, wait for `https://localhost/api/health` = 200, `npm run e2e` with `ADMIN_EMAIL` / `ADMIN_PASSWORD` from `.env`, `down -v`, then `start` the human's stack. The human gave standing permission (2026-12-04) to stop and restart their stack for E2E; do it without asking.
- Backend `dotnet test` prints its summary in Chinese (`已通过!`, `失败`, `通过`): grep for those, not "Passed!".
- SonarCloud PR analysis still needs the project rebound to this repository (push-to-main analysis works).
- If the `sonar` job fails with HTTP 500s / `ce/submit` or CE-task `FAILED` errors (or `api/ce/task` says "Project doesn't exist"), suspect lost SonarCloud user permissions on the project first (happened 2026-12-04; the human re-granted them in the SonarCloud UI), not an outage.
- Main Session usage: before handing over at the end of a cycle, run `node scripts/session-usage.mjs <current session id prefix>` for the quality record's `Main | orchestrator` row (no `/cost` needed). When one session spans several cycles, subtract the previous cycle's figures.
- Data key rotation (none exists yet) must also recompute every `*_fingerprint` column: the backfill only fills NULLs (audit finding F4 of cycle 3b).
- E2E verifies the forwarded-headers trust behind Caddy (sign-in / sign-out need the forwarded scheme); run it whenever `ForwardedHeadersSetup`, `AuthSetup` or the Caddyfile changes.
- **IPv6 guard**: the site is IPv4 only (no AAAA record, Docker defaults, no `/etc/docker/daemon.json` on the VM). The compose network has no IPv6, so if an AAAA record is ever added, Docker's userland proxy would present every IPv6 visitor as the gateway address and they would share one rate-limit budget. Before adding an AAAA record, enable IPv6 on the compose network and repeat the PC + phone rate-limit test.
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
- Analyzer measurement recipe: `dotnet build backend/CoreSuite.slnx --no-incremental -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true -p:TreatWarningsAsErrors=false`, then deduplicate `file(line,col): warning ID` (the console summary repeats every warning). Building with `GenerateDocumentationFile=true` rewrites `openapi.json`: restore it after a measurement.
