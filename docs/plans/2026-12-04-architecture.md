# Plan: Architecture cycle (APPROVED by the human 2026-12-04; all cycles DONE 2026-12-04)

Previous archives (newest first): `docs/plans/2026-12-04-gates.md` (read its "Cycle 2 outcome" and "Cycle 3 outcome" before touching `backend/.editorconfig`, `Directory.Build.props`, logging, case-insensitive queries, XML-doc comments or the OpenAPI setup), `docs/plans/2026-12-04-robustness.md` (read its "Cycle 4 outcome" before touching auth, storage, rate limiting or forwarded headers), `docs/plans/2026-12-04-slice-03-employees.md`, `docs/plans/2026-12-03-slice-02-candidate-flow.md`, `docs/plans/2026-12-03-slice-01-auth-sites-storage.md`.

Design source: `docs/reviews/2026-12-04-architecture-assessment.md` §2 and §4 ("ratchet, don't sweep"). ArchUnitNET is an approved package for this cycle only (`TngTech.ArchUnitNET.xUnit` 0.13.5, published 2026-10-26, xunit v2; brings `Mono.Cecil` transitively), test project `CoreSuite.UnitTests` only.

## Acceptance criteria (tooling cycle, no slice doc; CONFIRMED by the human 2026-12-04)
- **AC-A.1** Given a controller (type deriving `ControllerBase`) depends on a `DbContext` subclass, `dotnet test` fails and names the type.
- **AC-A.2** Given a type in module A depends on a type in module B other than a public interface named `I*Queries`, the tests fail.
- **AC-A.3** Given SharedKernel depends on a `CoreSuite.Modules.*` or `CoreSuite.Api` type, the tests fail.
- **AC-A.4** Given a type outside slice `Features.<Area>.<Slice>` (other than its area's controller) depends on that slice's `*Handler`, the tests fail.
- **AC-A.5** Given a domain type (module namespace outside `Features`; Identity module excluded with a written reason: it is built on ASP.NET Core Identity) depends on `Microsoft.AspNetCore.*`, the tests fail.
- **AC-A.6** Each rule's subject set is asserted non-empty (no vacuous pass after a rename).
- **AC-A.7** Each rule is seen failing against a deliberate local violation (not committed); recorded in the quality record.
- **AC-A.8** The two existing violations are fixed in production code, behaviour unchanged: tokens stay 43-char unpadded base64url via `System.Buffers.Text.Base64Url`; candidate detail loading moves into an area-shared query (`db.LoadCandidateDetailAsync`) used by both `GetCandidateHandler` and `CandidateReviewRunner`.
- **AC-A.9** All existing tests pass with unchanged assertions; all gates green.

## Measurement (2026-12-04, before any change)
Rules 1-3: 0 violations. Rule 4: 1 (`Features/Candidates/CandidateReview.cs:13`, `CandidateReviewRunner` -> `GetCandidateHandler`). Rule 5: 1 (`Candidates/CandidateToken.cs:3`, `Microsoft.AspNetCore.WebUtilities.WebEncoders`).

## Human decisions (Human Gate 1, 2026-12-04)
- Q1 Rule 4 also bars area-shared code from using a slice's handler (fix via a shared detail query): **yes**.
- Q2 Identity module excluded from rule 5 with a written reason: **yes**.
- Q3 No baseline mechanism (2 violations, both fixed): **yes**.

## Review cycles

### Cycle 1 — DONE (merged 2026-12-04, branch `feat/architecture-1-archunit`): ArchUnitNET five rules (AC-A.1 to AC-A.9)
Files: `backend/Directory.Packages.props`, `tests/CoreSuite.UnitTests/CoreSuite.UnitTests.csproj`, new `tests/CoreSuite.UnitTests/ArchitectureTests.cs`; production: `Hr/Candidates/CandidateToken.cs`, `Hr/Features/Candidates/CandidateReview.cs`, `Hr/Features/Candidates/GetCandidate/GetCandidateHandler.cs`, new `Hr/Features/Candidates/CandidateDetailQuery.cs`. No schema / API / frontend change, so no E2E and no `openapi.json` diff.

Quality record: `docs/quality/cycles/2026-12-04-feat-architecture-1-archunit.md` (audit: 1 must-fix fixed by the Main Session, 2 nits: one fixed, one not a defect).

#### Cycle 1 outcome
- `backend/tests/CoreSuite.UnitTests/ArchitectureTests.cs` enforces the five rules on every `dotnet test`. New code must keep them green; never add an exemption without human approval at a gate.
- Slice handlers are used only by their own slice, their area's controller and the module's `DependencyInjection`. Logic shared by several slices goes into an area-level query/extension (pattern: `Features/Candidates/CandidateDetailQuery.cs`, `LoadCandidateDetailAsync`), never through another slice's handler.
- Domain namespaces (module namespaces outside `Features`, Identity excepted) must not use `Microsoft.AspNetCore.*`; use BCL equivalents (`System.Buffers.Text.Base64Url`).
- Cross-module access is allowed only through a public `I*Queries` interface (none exists yet).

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
