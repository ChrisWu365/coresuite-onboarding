# Plan: none in progress

The Slice 05 plan is done and archived (`docs/plans/2026-12-06-slice-05-hs-acknowledgements.md`, record only). No cycle is `CURRENT`: start Phase 1 for the first roadmap item not marked done (Slice 06, `docs/slices/06-lifecycle-offboarding-dashboard.md`), including the Slice 06 open items below. Durable conventions: `docs/rules/01`-`05`.

## Open items
- Record the merge run of `feat/hs-3e-link-cancel` (run id: `gh run list --branch main --limit 1`) in `docs/quality/cycles/2026-12-06-feat-hs-3e-link-cancel.md` and its README row.
- Slice 06 (cycle 3a audit F1 / F3): tests for an ineligible employee on `POST employees/{id}/hs-link` and `/hs-link/email` (409 `employee_not_eligible`) and in `EmailOutboxProcessor` (attempt fails with `employee_not_eligible`, no email, no link), including the sender's employee share lock held while the status flips.
- Slice 06: add the HTTP test of 409 `employee_not_eligible` for an explicitly listed ineligible employee (decision (c) of cycle 2a), and the exclusion tests of AC-05.8.
- Slice 06 (cycle 3e audit F1): extend `EmailOutboxCancelTests.A_refused_copy_cancels_nothing` with the 409 `employee_not_eligible` path (ineligible employee with a `Pending` job: copy -> 409, job still `Pending`, no `HsLinkEmailCancelled` row); not testable before Slice 06 adds an ineligible lifecycle status.
- Slice 06 (cycle 3b note): `403 locked` portal test (ineligible employee) on all three public H&S endpoints.
- Slice 06 (cycle 2b note): add `Active` to the frontend `ELIGIBLE_STATUSES` (`assign-hs-document-dialog.tsx`) together with `HsAcknowledgement.AllowedStatuses()`.
- Slice 06 (lifecycle): `04-domain-rules.md` requires `Stateless` for `Employee.LifecycleStatus` (`Employee.cs` has none yet); add `Active` to `Contract.StatusesAllowingNewContract` (AC-04.1) and AC-04.3's HTTP test of the 409 `employee_not_eligible` path of `CreateContractHandler` (audit finding F5 of Slice 04 cycle 1).
- Known flaky (unrelated, not fixed): `employee-form-sheet.test.tsx` "ignores Escape and the overlay until the request has finished" failed once and passed on re-run (Slice 04 cycle 2).
- Auditor brief: ask `code-auditor` to check `03-verification.md` §3 lock-test coverage and mutation evidence for every new `Lock*Async` call (missed in Slice 04 cycle 3).

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done) → ~~robustness cycle~~ (done, `docs/plans/2026-12-04-robustness.md`) → ~~gates cycle~~ (done, `docs/plans/2026-12-04-gates.md`) → ~~architecture cycle~~ (done, `docs/plans/2026-12-04-architecture.md`) → ~~docs cycle~~ (done, `docs/plans/2026-12-05-docs.md`) → ~~Slice 04~~ (done, `docs/plans/2026-12-05-slice-04-contracts.md`) → ~~Slice 05~~ (done, `docs/plans/2026-12-06-slice-05-hs-acknowledgements.md`) → **Slice 06** (`docs/slices/06-lifecycle-offboarding-dashboard.md`). Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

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
- `dotnet ef` failing with a `ResolvePackageAssets` NullReferenceException: run `dotnet restore backend/CoreSuite.slnx --force` (Slice 05 cycle 1); if that is not enough, delete `backend/src/Modules/CoreSuite.Modules.Hr/obj/project.assets.json` and `project.nuget.cache` and run a plain `dotnet restore backend/CoreSuite.slnx` (cycle 2a).
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
- Analyzer measurement recipe: `dotnet build backend/CoreSuite.slnx --no-incremental -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true -p:TreatWarningsAsErrors=false`, then deduplicate `file(line,col): warning ID` (the console summary repeats every warning). Building with `GenerateDocumentationFile=true` rewrites `openapi.json`: restore it after a measurement.
- `scripts/e2e.mjs` starts `coresuite-e2e` with `SMTP_HOST=''`: the E2E stack never sends mail, queued link emails fail.
