# Plan: Slice 07 — email delivery through Resend (APPROVED by the human 2026-12-06)

Durable conventions: `docs/rules/01`-`05`. Previous plan: `docs/plans/2026-12-06-slice-06-lifecycle-offboarding-dashboard.md` (record only).

ACs: `docs/slices/07-email-resend.md` AC-07.1-07.9, CONFIRMED 2026-12-06. Every AC maps to a test named with its ID (`docs/rules/03-verification.md` §6).

## Human decisions (Human Gate 1, 2026-12-06)
- NuGet `Resend` 0.29.0 approved (official SDK `resend/resend-dotnet`, MIT; depends only on Microsoft.Extensions.Http / Options / AspNetCore.WebUtilities). MailKit is removed. No SMTP fallback.
- Delivery tracking stays in the Resend dashboard (webhooks would be a later slice). Bodies stay plain text. No idempotency keys (a send that times out after Resend accepted it may be retried by the outbox, as with SMTP).
- Batch sending only for outbox H&S link emails (Resend batch: max 100 emails, no attachments). Candidate links and contract emails stay single sends.
- Human must, before cycle 1 merges: verify the sending domain in Resend, create a sending-only API key, set `RESEND_API_KEY` and `EMAIL_FROM` in the VPS `~/coresuite/.env`. Without them email is off after deploy (outbox jobs fail and can be retried later).

## Review cycles

### Cycle 1 — DONE (merged 2026-12-06, record `docs/quality/cycles/2026-12-06-feat-resend-1-email.md`): Resend sender swap (branch `feat/resend-1-email`), AC-07.1-07.6, backend + config only
- `SharedKernel/ResendEmailSender.cs` replaces `SmtpEmailSender.cs` behind the unchanged `IEmailSender`. Settings record `ResendSettings(ApiKey, From)` from `Resend:ApiKey` / `Resend:From` (trimmed); `ToString()` never prints the key (AC-07.5). Empty `ApiKey` → `InvalidOperationException("Email is not configured ...")` before any HTTP call (AC-07.2). Key set but `From` empty or not a valid address → startup fails naming `Resend:From` (AC-07.3; options validation with `ValidateOnStart` or an equivalent check in `Program.cs`).
- Maps `to`, `subject`, plain-text body (`TextBody`) and the optional `EmailAttachment` (file name, bytes, content type) to the SDK's `EmailMessage` (AC-07.1). Our `EmailAttachment` collides by name with the SDK's: use an alias.
- Registration in `Program.cs` through the SDK's HttpClient (typed client / `AddResend` or equivalent) with a 10 s `HttpClient.Timeout` (AC-07.4); no retry handler in the sender (the outbox retries with back-off). Any non-success answer must throw (verify SDK behaviour, e.g. `ThrowExceptions = true`). Callers already catch every exception and log only its type: keep that, and update their comments that mention SMTP.
- Remove `MailKit` from `Directory.Packages.props` and `CoreSuite.SharedKernel.csproj`; add `Resend` 0.29.0. Delete `SmtpEmailSenderTests.cs` and `SmtpMessageTests.cs`; new unit tests: settings parsing / trimming, key redaction, not-configured throws with no HTTP call, startup validation, request shape through a fake `HttpMessageHandler` (POST `/emails`, `Authorization: Bearer`, from/to/subject/text, attachment base64 + filename + content type), `4xx`/`5xx` throw, timeout throws.
- Config: `.env.example` (`RESEND_API_KEY`, `EMAIL_FROM` replace `SMTP_*`), `docker-compose.yml` (`Resend__ApiKey`, `Resend__From`), `scripts/e2e.mjs` forces `RESEND_API_KEY=''` (AC-07.6), `.github/workflows/ci-cd.yml` comment. Docs: SMTP references in `docs/rules/01-backend-dotnet.md` and `03-verification.md`.
- Integration tests keep `RecordingEmailSender`; all must stay green unchanged. No OpenAPI or frontend change expected.

#### Cycle 1 outcome (read before cycle 2)
- `SharedKernel/ResendEmailSender.cs` holds `ResendSettings` (`FromConfiguration`, `Validate`, redacted `ToString`), `ResendEmailRegistration.AddResendEmail(services, settings)` (validates, registers the SDK with `ApiToken` + `ThrowExceptions = true`, 10 s timeout, `SocketsHttpHandler` with 2-min `PooledConnectionLifetime`, returns the `IHttpClientBuilder`) and `ResendEmailSender(IResend, ResendSettings)`. The SDK's typed client is named `IResend` (`AddHttpClient<IResend, ResendClient>`).
- Tests: `ResendEmailSenderTests.cs` wires the real `AddResendEmail` and swaps the primary handler for a `FakeHandler`; reuse it for batch tests. The SDK's per-item `Permissive` batch errors are not yet verified: prove them with a fake-handler test before relying on them. The batch method needs the same empty-key guard before any HTTP call.
- `EmailMessage.To` is a collection; SDK attachment `Content` is `byte[]`.

### Cycle 2 — DONE (merged 2026-12-06, record `docs/quality/cycles/2026-12-06-feat-resend-2-batch.md`): batched outbox (branch `feat/resend-2-batch`), AC-07.7-07.9, backend only
- Extend `IEmailSender` (the only email port) with a batch method taking up to 100 messages without attachments and returning one result per message (accepted / failed with exception-type-like reason); `ResendEmailSender` uses `EmailBatchAsync(..., EmailBatchValidationMode.Permissive, ct)`; `RecordingEmailSender` fails `undeliverable` recipients per item.
- `HsLinkService`: split token generation (in memory) from storing the hash, so links are stored only for accepted emails. `EmailOutboxProcessor`: claim up to 100 due jobs (`FOR UPDATE SKIP LOCKED`), share-lock their employees, skip ineligible / cancelled ones as today, generate links, one batch request, then per job store link + `MarkSent` or `AttemptFailed`; whole-request failure → every job `AttemptFailed`, no link stored. Status only through `EmailOutboxItem`'s state machine. Keep existing lock tests green (copy-new-link waits for an in-flight send).

#### Cycle 2 outcome
- `IEmailSender.SendBatchAsync` + `BatchEmail` / `BatchEmailResult`; Resend permissive batch returns accepted ids in `Data` (no index) and rejected ones in `Errors` by request index; mapped to `EmailRejected`. `HsLinkService.Prepare` / `StoreAsync`. `EmailOutboxProcessor` drains all due jobs per tick in batches of 100 (`ClaimDueEmailsAsync(now, limit)`); the old savepoint and `BatchSize = 20` are gone. Conventions moved to `docs/rules/01-backend-dotnet.md` (Email) and `03-verification.md` (test kits, Resend sender tests).
- Gate 2 accepted: unbounded tick, locks held across the batch request (≤ 10 s), whole-batch resend after a crash before commit.

## Open items
- VPS: the human must set `RESEND_API_KEY` and `EMAIL_FROM` in `~/coresuite/.env` (domain verified in Resend); until then email is off in production.
- Known flaky (unrelated, not fixed): `employee-form-sheet.test.tsx` "ignores Escape and the overlay until the request has finished" failed once and passed on re-run (Slice 04 cycle 2).
- Auditor brief: ask `code-auditor` to check `03-verification.md` §3 lock-test coverage and mutation evidence for every new `Lock*Async` call (missed in Slice 04 cycle 3).
- Planning brief: when a cycle changes a landing route, grep for hard-coded redirects to the old route (`routes/auth/callback.tsx`) and E2E URL assertions up front (Slice 06 cycle 3b).

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record). Order: ~~Slice 03 cycle 5~~ (done) → ~~robustness cycle~~ (done, `docs/plans/2026-12-04-robustness.md`) → ~~gates cycle~~ (done, `docs/plans/2026-12-04-gates.md`) → ~~architecture cycle~~ (done, `docs/plans/2026-12-04-architecture.md`) → ~~docs cycle~~ (done, `docs/plans/2026-12-05-docs.md`) → ~~Slice 04~~ (done, `docs/plans/2026-12-05-slice-04-contracts.md`) → ~~Slice 05~~ (done, `docs/plans/2026-12-06-slice-05-hs-acknowledgements.md`) → ~~Slice 06~~ (done, `docs/plans/2026-12-06-slice-06-lifecycle-offboarding-dashboard.md`). All items are done.

## Roadmap (human request 2026-12-06)
1. Slice 07: email delivery through Resend (`docs/slices/07-email-resend.md`, PRD §4) — done (`docs/plans/2026-12-06-slice-07-email-resend.md`).
2. Slice 08: email template management (`docs/slices/08-email-templates.md`, PRD §5) — ACs CONFIRMED 2026-12-06; Phase 1 design after Slice 07 ships.

When a plan is archived, carry this section into the next `.ai/current-plan.md`.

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
- `dotnet ef` failing with a `ResolvePackageAssets` NullReferenceException: run `dotnet restore backend/CoreSuite.slnx --force` (Slice 05 cycle 1); if that is not enough, delete `backend/src/Modules/CoreSuite.Modules.Hr/obj/project.assets.json` and `project.nuget.cache` and run a plain `dotnet restore backend/CoreSuite.slnx` (cycle 2a). If it still fails (cycle 3a): delete `obj/project.assets.json`, `obj/project.nuget.cache` and `obj/*.nuget.dgspec.json` in both `CoreSuite.Modules.Hr` and `CoreSuite.Api`, then `dotnet restore` each project separately (a solution-wide restore recreates the broken assets, so the per-project restore comes last). `dotnet ef migrations remove` needs a database; without one, delete the migration files by hand and rebuild.
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
- Analyzer measurement recipe: `dotnet build backend/CoreSuite.slnx --no-incremental -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true -p:TreatWarningsAsErrors=false`, then deduplicate `file(line,col): warning ID` (the console summary repeats every warning). Building with `GenerateDocumentationFile=true` rewrites `openapi.json`: restore it after a measurement.
- `scripts/e2e.mjs` starts `coresuite-e2e` with `RESEND_API_KEY=''`: the E2E stack never sends mail, queued link emails fail.
