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

No `TODO` slice is left: the next session asks the human which slice comes next (or takes new requirements).

## Active design notes

None (no slice `IN_PROGRESS`). Phase 1 writes the approved design of the current slice here; it is cleared when the slice is `DONE`.

## Open items
- Check run 47630615283 (Slice 08 merge to `main`); the next session's pipeline check closes this item.
- Frontend: `features/hr/email-templates/confirm-dialog.tsx` is the third confirm-dialog copy; the next slice that needs one promotes it to `features/hr/shared/` (Slice 08 retro §3).
- VPS: the human must set `RESEND_API_KEY` and `EMAIL_FROM` in `~/coresuite/.env` (domain verified in Resend); until then email is off in production.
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
- `scripts/e2e.mjs` starts `coresuite-e2e` with `RESEND_API_KEY=''`: the E2E stack never sends mail, queued link emails fail.
- Email wording lives in `hr.email_templates` (Slice 08): a new email kind needs a new `EmailTemplateKey`, a catalogue entry (`EmailTemplates/EmailTemplateCatalog.cs`) and rendering through `RenderEmailAsync`; startup seeding inserts missing keys. A missing row throws (no fallback).
- Main Session usage for the Slice Retrospective: `node scripts/session-usage.mjs <session id prefix>` (no `/cost` needed); run it for every Main Session of the slice.
