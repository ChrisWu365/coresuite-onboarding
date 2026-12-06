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
- [ ] 09 Managed deployment secrets — `IN_PROGRESS` ([slice](../docs/slices/09-deploy-secrets.md)): design approved 2026-12-06 (Gate 1b), Phase 2/3 next

## Active design notes

Slice 09 (approved 2026-12-06, Human Gate 1b; ACs in `docs/slices/09-deploy-secrets.md`). CI and deploy only, no backend / frontend / DB change.
- `scripts/render-env.mjs` (Node built-ins only), first step of the `deploy` job, before image builds: reads the seven secrets from env, validates (required five; `EMAIL_FROM` when `RESEND_API_KEY`; no CR/LF; no `;` in `POSTGRES_PASSWORD`; errors name the secret, never the value), writes a mode-600 payload in `$RUNNER_TEMP` (line 1 sha256 of `DATA_ENCRYPTION_KEY`, line 2 sha256 of `POSTGRES_PASSWORD`, then the `.env` body incl. `IMAGE_REPO` / `IMAGE_TAG`), removed at job end. Quoting proven by a `docker compose config` round-trip test.
- `deploy/apply-env.sh` (bash on the VPS), scp'd next to `docker-compose.yml`, payload over SSH stdin. Guard: hash `App__DataEncryptionKey` (container `api`) and `POSTGRES_PASSWORD` (container `postgres`) from `docker inspect`; mismatch → exit 1 naming the setting, nothing written; no containers → allowed (human decision, gap documented in the runbook). Write `.env.tmp` with umask 077, `mv -f` to `.env`. No `.env.bak` (human decision).
- `ci-cd.yml`: `deploy` gets `environment: production` (deployment branches: `main`; the four `VPS_*` secrets move there too, human decision); drops the `test -f .env` preflight and the `sed` image-tag edit. The script tests run with lcov coverage in the `sonar` job (fed to Sonar; `deploy` needs `sonar`) and, for fork PRs, in the `frontend` job (audit finding 4: no separate job).
- Tests: `scripts/render-env.test.mjs`, `deploy/apply-env.test.mjs` (fake `docker` on PATH). S4036 hotspots expected: name them at Gate 2.
- Docs: `bootstrap-vps.sh` creates the folder only; `.env.example` marked local/E2E only; `deploy/README.md` lists secrets and the one-time migration; env facts updated. AC-09.8 is verified on the first real deploy.

## Open items
- Frontend: `features/hr/email-templates/confirm-dialog.tsx` is the third confirm-dialog copy; the next slice that needs one promotes it to `features/hr/shared/` (Slice 08 retro §3).
- Production email: the human sets `RESEND_API_KEY` and `EMAIL_FROM` as `production` environment secrets (domain verified in Resend); until then email is off in production.
- Slice 09: verify AC-09.8 (a changed `production` secret takes effect) on the first real deploy after the merge.
- Known flaky (unrelated, not fixed): `employee-form-sheet.test.tsx` "ignores Escape and the overlay until the request has finished" failed once and passed on re-run (Slice 04).
- Auditor brief: ask `code-auditor` to check `03-verification.md` §3 lock-test coverage and mutation evidence for every new `Lock*Async` call (missed in Slice 04).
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
- `scripts/e2e.mjs` starts `coresuite-e2e` with `RESEND_API_KEY=''`: the E2E stack never sends mail, queued link emails fail.
- Email wording lives in `hr.email_templates` (Slice 08): a new email kind needs a new `EmailTemplateKey`, a catalogue entry (`EmailTemplates/EmailTemplateCatalog.cs`) and rendering through `RenderEmailAsync`; startup seeding inserts missing keys. A missing row throws (no fallback).
- Main Session usage for the Slice Retrospective: `node scripts/session-usage.mjs <session id prefix>` (no `/cost` needed); run it for every Main Session of the slice.
