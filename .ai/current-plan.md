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
- [ ] 15 H&S templates and quiz — `TODO`
- [ ] 16 H&S induction — `TODO`
- [ ] 17 Activation queue — `TODO`

Slices 10-17 deliver PRD §7 (`docs/NZ_ONBOARDING_COMPLIANCE_SPEC.md`); its seven decisions (2026-12-07) are binding for all of them. Order constraints: 12 before 13, 15 before 16, 13 before 14 and 16, 17 last.

## Active design notes

None (no slice `IN_PROGRESS`). Phase 1 writes the approved design of the current slice here; it is cleared when the slice is `DONE`.

## Open items
- Slices 16 / 17: test kits (`PortalTestKit.cs`, `UnitTests/CandidateTransitionTests.cs`) set `ReadyForActivation` / `Active` through the private `Status` setter by reflection because no trigger reaches them yet (Slice 13 audit, deferred); each slice replaces it for the status it adds a trigger to (`ContractSigned` uses the real trigger since Slice 14).
- Slice 17: Convert is interim (AC-13.23: from `ContractReady`, `ContractSigned` (AC-14.11, agreement moves as `Signed`) or `ReadyForActivation`, candidate -> `Active`, agreement moves to the employee as `Sent` with `candidate_id` kept). "Activate Worker" replaces it and must handle candidates already converted this way (unsigned agreement on the employee, H&S through the employee link flow).
- Several audit rows of one entity in one transaction are spaced one microsecond apart (`AgreementGenerator`, `SubmitCandidate`, `ConvertCandidateHandler`); history and the activity feed order by time and v7 ids made in one millisecond do not order. New multi-row handlers do the same.
- Audit history keeps legacy candidate names (`Submitted`, `ChangesRequested`, `Approved`, `ReviewStarted`): keep them in `candidate-history.tsx`.
- Local stack: after `scripts/e2e.mjs` restarts it, the `gotenberg` container does not exist until `docker compose up -d --build`; previews 502 until then.
- Slice 16: add the signed H&S acknowledgement download to the portal summary (Slice 14 added the signed agreement: `hasSignedAgreement`, `GET …/agreement/signed`, allowed for `ContractSigned`, `ReadyForActivation`, `Active`); the completion email attaches the signed agreement again (Slice 14 Gate 1a: no resend button for a failed signed-copy email). A finished candidate whose link expired has no self-service resend (human, Slice 11 Gate 1a).
- Production email: `RESEND_API_KEY` and `EMAIL_FROM` are `production` secrets since 2026-12-06 and were deployed; the human confirms delivery by sending a candidate link to themselves.
- Slice 09 follow-ups: the first `production` deploy (run 47639551705 rerun) went green but took the site down: the `DOMAIN` secret was `localhost` (Caddy served only its internal-CA site, `ERR_SSL_PROTOCOL_ERROR`). The human corrected the secret; attempt 3 of the same run (2026-12-07) restored the site (Let's Encrypt certificate, issuer `https://coresuite-hr.eastus.cloudapp.azure.com/`), which also confirms AC-09.8 for `DOMAIN`. `fix/09-domain-guard` adds the `DOMAIN` validation (AC-09.11) and the post-deploy public health check (AC-09.12). The human deletes the repository-level copies of the runtime and `VPS_*` secrets (keep `SONAR_TOKEN`), see `deploy/README.md` step 6; AC-09.8 is confirmed for `DOMAIN` (above).
- Known flaky (unrelated, not fixed): `employee-form-sheet.test.tsx` "ignores Escape and the overlay until the request has finished" failed once and passed on re-run (Slice 04).
- Auditor brief: ask `code-auditor` to check `03-verification.md` §3 lock-test coverage and mutation evidence for every new `Lock*Async` call (missed in Slice 04).
- Planning brief: when a design narrows the guard on the only path that creates an entity (Convert creates every employee), check what still reaches it before Gate 1b (Slice 13, AC-13.23).
- Planning brief: when a slice changes a landing route, grep for hard-coded redirects to the old route (`routes/auth/callback.tsx`) and E2E URL assertions up front (Slice 06).

## Environment facts

- Frontend gates: `npm run lint && npm run type-check && npm run test && npm run build` (lint is type-aware, ~25 s). Since gates cycle 1 (LF working trees) `npm run build` no longer leaves a line-ending diff in `src/routeTree.gen.ts`; a real diff there is now a CI failure.
- Boundary rule: `frontend/eslint.config.js` (`eslint-plugin-boundaries`); fix violations by moving code to `features/<module>/shared/` or `src/api/`, never by exceptions. Cross-feature composition happens in route files (render prop pattern, see `routes/employees/$employeeId.tsx`).
- Browser E2E recipe: `node scripts/e2e.mjs` from the repo root (stops the local stack only if it runs, isolated `coresuite-e2e` stack, health wait, Playwright with the `.env` admin account, always `down -v` and local restart; about 5 min with a warm Docker cache, run in the foreground with a 10-minute timeout). Standing permission: AGENTS.md §5 gate 4. If the harness kills it for low memory, run the steps it prints (`> ...` lines) as separate foreground calls. Pipeline watch: `node scripts/watch-run.mjs <run-id>` in the background.
- Console language is machine-specific: on the original dev machine `dotnet test` prints its summary in Chinese (`已通过!`, `失败`, `通过`); elsewhere it may be English (`Passed!`, `Failed!`). Check the first run's output and grep for what this machine prints.
- SonarCloud PR analysis still needs the project rebound to this repository (push-to-main analysis works).
- If the `sonar` job fails with HTTP 500s / `ce/submit` or CE-task `FAILED` errors (or `api/ce/task` says "Project doesn't exist"), suspect lost SonarCloud user permissions on the project first (happened 2026-12-04; the human re-granted them in the SonarCloud UI), not an outage.
- Data key rotation (none exists yet) must also recompute every `*_fingerprint` column: the backfill only fills NULLs (audit finding F4 of cycle 3b).
- E2E verifies the forwarded-headers trust behind Caddy (sign-in / sign-out need the forwarded scheme); run it whenever `ForwardedHeadersSetup`, `AuthSetup` or the Caddyfile changes.
- **IPv6 guard**: the site is IPv4 only (no AAAA record, Docker defaults, no `/etc/docker/daemon.json` on the VM). The compose network has no IPv6, so if an AAAA record is ever added, Docker's userland proxy would present every IPv6 visitor as the gateway address and they would share one rate-limit budget. Before adding an AAAA record, enable IPv6 on the compose network and repeat the PC + phone rate-limit test.
- `dotnet ef` failing with a `ResolvePackageAssets` NullReferenceException: run `dotnet restore backend/CoreSuite.slnx --force` (Slice 05 cycle 1); if that is not enough, delete `backend/src/Modules/CoreSuite.Modules.Hr/obj/project.assets.json` and `project.nuget.cache` and run a plain `dotnet restore backend/CoreSuite.slnx` (cycle 2a). If it still fails (cycle 3a): delete `obj/project.assets.json`, `obj/project.nuget.cache` and `obj/*.nuget.dgspec.json` in both `CoreSuite.Modules.Hr` and `CoreSuite.Api`, then `dotnet restore` each project separately (a solution-wide restore recreates the broken assets, so the per-project restore comes last). `dotnet ef migrations remove` needs a database; without one, delete the migration files by hand and rebuild.
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
- Analyzer measurement recipe: `dotnet build backend/CoreSuite.slnx --no-incremental -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true -p:TreatWarningsAsErrors=false`, then deduplicate `file(line,col): warning ID` (the console summary repeats every warning). Building with `GenerateDocumentationFile=true` rewrites `openapi.json`: restore it after a measurement.
- **Production secrets** (Slice 09): GitHub environment `production` (deployment branch `main`) holds every runtime secret and the `VPS_*` SSH secrets; the deploy job renders `~/coresuite/.env` with `scripts/render-env.mjs` and writes it with `deploy/apply-env.sh`, which refuses a changed `DATA_ENCRYPTION_KEY` / `POSTGRES_PASSWORD`. Never hand-edit the VPS `.env`. A new runtime setting needs: `.env.example`, `docker-compose.yml`, the `REQUIRED` / `OPTIONAL` lists in `render-env.mjs`, the `env:` of the render step, and `deploy/README.md`. Script tests: `node --test 'scripts/*.test.mjs' 'deploy/*.test.mjs'` (run from Git Bash on Windows so `bash` is Git's).
- **Public rate limits** (Slice 10): `public-lookup` 30 / min per IP (GETs, invalid-token probes), `public-write` 120 / min per IP (portal step saves and submit), uploads 10 / min; configurable as `RateLimiting:*PerMinute`. A new public write route takes `[EnableRateLimiting(PublicRateLimiting.WritePolicy)]`. Every admin and public controller sends `Cache-Control: no-store` and `nosniff` (`[NoStore]` on the controller bases).
- **Candidate onboarding data** (Slice 10): wizard fields live on `Candidate` (`Candidate.Onboarding.cs`), encrypted through `ProtectedFields`; completeness has one definition (`MissingFields` / `CompletedSteps`, takes the NZ day); each step save writes a `StepSaved` audit row with the step name only. Tests fill candidates through `CandidateFill` helpers (unit and integration), never a shortcut to `Submitted`.
- `scripts/e2e.mjs` starts `coresuite-e2e` with `RESEND_API_KEY=''`: the E2E stack never sends mail, queued link emails fail.
- **Portal link lifecycle** (Slice 11): `POST /api/public/candidates/{token}/resend-link` rotates an expired token and sends the `LinkResent` email inside the row lock (send failure → 503, rollback, old token kept); `GET …/summary` is the masked read-only view (own response type; never add full IRD / bank / health free text to it). 429 responses carry `no-store` / `nosniff` (set in `PublicRateLimiting`, the limiter runs before MVC). `ErrorKind.ServiceUnavailable` maps to 503.
- Email wording lives in `hr.email_templates` (Slice 08): a new email kind needs a new `EmailTemplateKey`, a catalogue entry (`EmailTemplates/EmailTemplateCatalog.cs`) and rendering through `RenderEmailAsync`; startup seeding inserts missing keys. A missing row throws (no fallback).
- **Contract templates** (Slice 12): `api/admin/contract-templates`; versions are immutable whole numbers, latest = `(template, current_version)` row (no `is_latest` column); `.docx` rules in `Features/ContractTemplates/DocxUploadRules.cs` (10 MB, 1,000 entries, 50 MB unpacked measured, no `.docm`, no external non-hyperlink relationships). Converter: Gotenberg 8.30.0 sidecar, `mem_limit` 512m, only on the `internal: true` `converter` network (api joins `default` + `converter`), checked by `scripts/compose.test.mjs`; tests use `FakePdfConverter` (`ApiFactory`, `BeforeConvert` hook).
- Main Session usage for the Slice Retrospective: `node scripts/session-usage.mjs <session id prefix>` (no `/cost` needed); run it for every Main Session of the slice.
- **Onboarding statuses** (Slice 13): `Draft -> Invited -> DetailsSubmitted -> (PendingReview) -> ContractReady -> ContractSigned -> ReadyForActivation -> Active`, plus `Rejected`; machine in `Candidates/Candidate.StateMachine.cs`, agreement rules in `Candidate.Agreement.cs`, generation in `Features/Candidates/AgreementGenerator.cs` (merge + `IPdfConverter` before any file is stored; 502 = nothing changed). The invite locks `contract_template_version_id` and `hr.candidate_hs_versions`; tests need an active contract template (`CreateApiClientAsync` ensures one; E2E `publishContractTemplate`).
- **E-signature** (Slice 14): `Features/CandidatePortal/SignAgreement/` (`AgreementSealer`, `CertificatePage`, `SignatureRules`, `SignatureImage`); `hr.contract_signatures` (one row per contract, unique `contract_id`); PDFsharp fonts are embedded Liberation Sans (`SignAgreement/Fonts/`, OFL) through `LiberationFontResolver` (never system fonts: the container has none). **PDFsharp stays on 6.2.4**: 6.5.0+ is `AGPL-3.0-only` and needs a licence key; check the licence before any upgrade. `System.Security.Cryptography.Pkcs` 10.0.15 is pinned (human-accepted 2026-12-08) because PDFsharp pulls in vulnerable 8.0.1; drop the pin when PDFsharp no longer needs it. Tests: `FakePdfConverter.Output` is a real one-page PDF, `OutputOverride` forces an unreadable one; `PngKit` (unit, linked into integration).
- `pdfjs-dist` 6.5.438 (exact) renders PDFs in the portal (`features/hr/portal/pdf-render.ts`, lazily loaded chunk; DPR capped at 2, pages drawn on intersection); unit tests mock `pdf-render` globally in `src/test/setup.ts`.
