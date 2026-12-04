# Plan: none in progress (next: docs cycle, needs Phase 1)

Previous archives (newest first): `docs/plans/2026-12-04-architecture.md` (read its "Cycle 1 outcome" before adding slices, handlers or cross-module access), `docs/plans/2026-12-04-gates.md` (read its "Cycle 2 outcome" and "Cycle 3 outcome" before touching `backend/.editorconfig`, `Directory.Build.props`, logging, case-insensitive queries, XML-doc comments or the OpenAPI setup), `docs/plans/2026-12-04-robustness.md` (read its "Cycle 4 outcome" before touching auth, storage, rate limiting or forwarded headers), `docs/plans/2026-12-04-slice-03-employees.md`, `docs/plans/2026-12-03-slice-02-candidate-flow.md`, `docs/plans/2026-12-03-slice-01-auth-sites-storage.md`.

## Next step
Start the **docs cycle** from the roadmap below with Phase 1 (AGENTS.md §4): read `docs/reviews/2026-12-04-architecture-assessment.md` §4 and the docs-cycle items under "Open items", draft ACs (no slice doc), and get `APPROVED` at Human Gate 1. Docs only, so no pipeline run.

## Open items
- **Pipeline result of gates 3**: run 47305159795 green; recorded and committed with architecture cycle 1.
- **Pipeline result of architecture 1**: see its quality record.
- **Docs-cycle item (architecture 1)**: write the five architecture rules (and the area-shared query pattern) into `docs/rules/01-backend-dotnet.md`, pointing at `ArchitectureTests.cs`.
- **Docs-cycle item (gates 2 audit F1)**: `docs/rules/01-backend-dotnet.md` must state that file downloads return plain `ActionResult` with `[ProducesResponseType]` metadata (`DocumentsController.Download`).
- **Docs-cycle item (gates 3)**: promote the analyzer / code-style conventions (`[LoggerMessage]`, `FromSql` case-insensitive lookups, `<c>` not `<see cref>` in contract types, no `dotnet format style` for IDE0005) into `docs/rules/01-backend-dotnet.md`.

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done) → ~~robustness cycle~~ (done, `docs/plans/2026-12-04-robustness.md`) → ~~gates cycle~~ (done, `docs/plans/2026-12-04-gates.md`) → ~~architecture cycle~~ (done, `docs/plans/2026-12-04-architecture.md`) → **docs cycle (next)** (promote conventions to `docs/rules/`, fix drifted rule text, `05-golden-sample.md`, AGENTS.md step 7a). Optimistic concurrency (`xmin`) applies from Slice 04 on for long-lived edit forms. Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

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
