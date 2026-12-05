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
2. **DONE (merged 2026-12-05): `feat/contracts-2-send`**: `IEmailSender` PDF attachment, `POST /api/admin/contracts/{id}/send` under the row lock (502 `contract_email_failed`, nothing changed), shared lazy expiry on send and cancel (F3 of cycle 1 closed), send dialog. ACs: 04.6, 04.7, 04.8, 04.15, 04.18 (send), 04.19 (reworded at Gate 2: serialised, at most one email). Record: `docs/quality/cycles/2026-12-05-feat-contracts-2-send.md`.
3. **DONE (merged 2026-12-05): `feat/contracts-3-signed`** (Human Gate 1b APPROVED 2026-12-05; record `docs/quality/cycles/2026-12-05-feat-contracts-3-signed.md`; cancel lock test strengthened to `FOR KEY SHARE`, audit M1): signed upload endpoint (`POST /api/admin/contracts/{id}/signed`, multipart `file`; reuse `PdfFile()` and `DocumentFileCommit`, no orphan file on 409) under the contract row lock, with lazy expiry first via `ContractExpiry.ExpireIfLapsedAsync` (a lapsed `Sent` contract: persist `Expired`, 409, AC-04.15); then the signed-upload dialog (shown only for `Sent`; invalidate `contractsKey` and `employeeDetailKey`, since the signed PDF is an employee document) and an E2E journey (upload, failing send with the 502 message, unsigned download; see Gate 1b decision 1) in `frontend/e2e/`. ACs: 04.10, 04.11, 04.13, 04.15 (signed upload 409), 04.18 (signed). Keep near 10 production files; separate backend and frontend delegations.
   - **Human Gate 1b APPROVED (2026-12-05), both recommended defaults:**
     1. **E2E without a mail sink**: `SmtpEmailSender` always uses STARTTLS with certificate validation, so a sink would need a trusted cert or weakened validation. `frontend/e2e/contracts.spec.ts` covers upload, send fails with the 502 "could not be emailed" message, download of the unsigned PDF. The signed upload is covered by integration tests (`RecordingEmailSender`) and component tests.
     2. **Row lock held across the file write**: a concurrent cancel waits and then meets `Signed` (409), so no signed PDF lands on a cancelled contract.
   - **Design**: handler `Features/Contracts/SignContract/SignContract.cs`: transaction, `LockContractByIdAsync` (404), `ExpireIfLapsedAsync` (409 `contract_expired`), new `Contract.EnsureCanSign()` (409 for any status but `Sent`, before any storage write: AC-04.11 no orphan), store via `DocumentFileCommit` as a `SignedContracts` document owned by the employee, `contract.Sign(documentId, now)`, `ContractSigned` audit in the same save, commit. Never touches `Employee.LifecycleStatus` (AC-04.13, explicit test). Controller action `POST {id:guid}/signed` with `PdfFile()` (400 before the handler). No migration. Frontend: `sign-contract-dialog.tsx` (shown only for `Sent`), `uploadSignedContract` in `contracts-api.ts`, signed download link in `contract-row.tsx`, invalidate `contractsKey` + `employeeDetailKey`. About 8 production files.

## Notes from cycle 2 (read before cycle 3)
- Code: `Features/Contracts/ContractExpiry.cs` (`ExpireIfLapsedAsync`: fires `Expire`, writes `ContractExpired`, saves and commits, returns true; the handler then returns `ContractErrors.Expired`), `Features/Contracts/SendContract/SendContract.cs` (lock -> 404 -> lazy expiry 409 -> state 409 -> date 400 -> email -> transition), `Contract.EnsureCanSend` / `NeedsExpiry`. Reuse the same order for the signed upload.
- SharedKernel: `ErrorKind.BadGateway` maps to 502 `ProblemDetails`; `IEmailSender.SendAsync(..., ct, EmailAttachment? attachment = null)`; `SmtpEmailSender.BuildMessage` is public static for unit tests.
- Tests: `RecordingEmailSender` (in `ApiFactory.cs`) records attachments and has a `BeforeSend` hook (gate or throw; reset in `finally`; safe only because the shared collection runs serially). `ContractKit.SendAsync`, `MoveToLapsedSentAsync`.
- Frontend: `send-contract-dialog.tsx`; `sendContract` maps a 502 `detail` into an `ApiFieldError` under `status` so the shared form error shows it. The generated `SendContractRequest` needs `expiresOn: null` when no date.
- Known flaky (unrelated, not fixed): `employee-form-sheet.test.tsx` "ignores Escape and the overlay until the request has finished" failed once and passed on re-run.
- Cycle 2 was 15 production files (plan said about 10): count SharedKernel and DI/controller wiring at Gate 1.

## Notes from cycle 1 (read before cycle 2)
- Code: `Contracts/Contract.cs` (state machine, `EffectiveStatus(today)`, `IsAllowedFor`), `Contracts/ContractLocks.cs` (`LockContractByIdAsync`), `Features/Contracts/*` (`ContractsController`, `ContractResponse.cs` with `ContractErrors` and `ContractQueries`), `Auditing/AuditLog.cs` (`AddContractTransition`, `ContractAuditActions`; the sign action constant is `ContractAuditActions.ContractSigned`). Frontend: `frontend/src/features/hr/contracts/*`, composed in `src/routes/employees/$employeeId.tsx`.
- `ContractStatus.Signed` carries the one human-approved `[SuppressMessage]` for CA1720. Any other CA1720 hit is renamed or raised with the human, never suppressed.
- Integration tests reach statuses only through the entity: `ContractKit.MoveToAsync(status, contractId)` loads, fires the transitions, saves; never raw SQL for `status` (audit finding F1 of cycle 1). Expired: `Send(now - 3 days, NZ yesterday)` then `Expire(NZ today)`.
- `employeeDetailKey` lives in `frontend/src/api/query-keys.ts`; invalidate it whenever a contract action adds a document (signed upload in cycle 3).
- `dotnet-ef` is a repo-local tool (`dotnet-tools.json`, 10.0.15): `dotnet tool restore`, then `dotnet ef ...` (process cycle 1).
- Cycle 1 was 29 production files; keep cycle 2 near 10.

## Open items
- **Process cycle 1 DONE (merged 2026-12-05, `feat/process-1-factory`)**: kick-off step, fresh-machine bootstrap, Gate 1a/1b, versioned permission allowlist, repo-local `dotnet-ef`; also carried the cycle 2 pipeline result. Record: `docs/quality/cycles/2026-12-05-feat-process-1-factory.md`; merge run 47463875095 succeeded and is recorded (committed with process cycle 2).
- **Process cycle 2 DONE (2026-12-05, `feat/process-2-scripts`)**: `scripts/watch-run.mjs <run-id>` (pipeline watch, fails fast on unknown run id) and `scripts/e2e.mjs` (whole E2E gate; admin account from `docker compose config`, never printed). AGENTS.md §4 Phase 4 / §5 gate 4 and `03-verification.md` point at them. The allow rules `Bash(node scripts/watch-run.mjs:*)` and `Bash(node scripts/e2e.mjs)` are added by the human (agents cannot edit permission settings). Record: `docs/quality/cycles/2026-12-05-feat-process-2-scripts.md`. Merged 2026-12-05; merge run 47468883883 failed the SonarCloud gate (`jssecurity:S8705`, command argument injection at `scripts/watch-run.mjs:24`), recorded in that record. Fix branch `feat/process-2-sonarfix` (run id parsed into a number, only the rebuilt string reaches `gh`); merge run 47475813560 cleared S8705 but still failed the gate (`new_security_rating` B) on three `S4036` (PATH lookup) findings: `scripts/e2e.mjs:50`, `:84`, `scripts/watch-run.mjs:28`. As for `diff-size.mjs` (quality cycle 1), the human reviews them as Safe in SonarCloud (local developer tooling, never deployed), then `gh run rerun 47475813560 --failed`; record the result in the process-2 record and README row. Process cycle 2's Gate 2 summary missed naming them, which `03-verification.md` §5 requires.
- `04-domain-rules.md` requires `Stateless` for `Employee.LifecycleStatus`; `Employee.cs` has none yet. Address in Slice 06 (lifecycle), together with AC-04.3's test: an HTTP test of the 409 `employee_not_eligible` path of `CreateContractHandler` (audit finding F5 of cycle 1) and adding `Active` to `Contract.StatusesAllowingNewContract` (AC-04.1).

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done) → ~~robustness cycle~~ (done, `docs/plans/2026-12-04-robustness.md`) → ~~gates cycle~~ (done, `docs/plans/2026-12-04-gates.md`) → ~~architecture cycle~~ (done, `docs/plans/2026-12-04-architecture.md`) → ~~docs cycle~~ (done, `docs/plans/2026-12-05-docs.md`) → **Slice 04 (in progress)** (promote conventions to `docs/rules/`, fix drifted rule text, `05-golden-sample.md`, AGENTS.md step 7a). Optimistic concurrency (`xmin`) applies from Slice 04 on for long-lived edit forms. Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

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
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
- Analyzer measurement recipe: `dotnet build backend/CoreSuite.slnx --no-incremental -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true -p:TreatWarningsAsErrors=false`, then deduplicate `file(line,col): warning ID` (the console summary repeats every warning). Building with `GenerateDocumentationFile=true` rewrites `openapi.json`: restore it after a measurement.
