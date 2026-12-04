# Plan: Gates cycle (APPROVED by the human 2026-12-04)

Previous archives (newest first): `docs/plans/2026-12-04-robustness.md` (its cycle outcomes and environment facts still apply; read the "Cycle 4 outcome" before touching auth, storage, rate limiting or forwarded headers), `docs/plans/2026-12-04-slice-03-employees.md`, `docs/plans/2026-12-03-slice-02-candidate-flow.md`, `docs/plans/2026-12-03-slice-01-auth-sites-storage.md`. Design source: `docs/reviews/2026-12-04-architecture-assessment.md` §1, §2, §4 ("ratchet, don't sweep").

## Acceptance criteria (tooling cycle, no slice doc; CONFIRMED by the human 2026-12-04)
- **AC-G.1** Given a fresh checkout on Windows or Linux, text files have LF endings in the working tree, and a build / `generate-api` / `npm run build` produces no diff.
- **AC-G.2** Given a stale `openapi.json`, `schema.d.ts` or `routeTree.gen.ts` is committed, CI fails and names the file; with fresh files it passes.
- **AC-G.3** Given code violating a `latest-recommended` .NET analyzer rule, `dotnet build backend/CoreSuite.slnx -warnaserror` fails.
- **AC-G.4** Given code violating an enforced code-style rule, the build fails (locally and in CI).
- **AC-G.5** Analyzer findings are fixed, not suppressed; the only exceptions are the human-approved rule settings below, each with a written reason in `.editorconfig`.
- **AC-G.6** All existing tests pass with unchanged assertions.

## Measurement (2026-12-04, before any change)
- `latest-recommended` (deduplicated): tests: CA1707 439, CA2027 9 (`Task.WhenAny` + `Task.Delay` "still blocked" checks), CA1305 5, CA1822 2, CA1711 1 (`ApiCollection`); migrations: CA1861 6; src: CA1848 4 (`Login.cshtml.cs`, `CandidateLinkService`, `CandidateDocumentStore`, `IdentitySeeder`), CA1871 3 (the three upload handlers, `ThrowIfNull` on a nullable struct), CA1716 3 (`Error`, namespace `...Features.Me`, `IEmailSender.SendAsync(to, ...)`), CA1304/CA1311/CA1862 in `Sites/SiteRules.cs:24` (EF query: keep it translatable), CA1822 `DocumentsController.Download` (a real defect: hard-codes 404 instead of the shared `ToProblem` mapping).
- Candidate code-style set (file-scoped ns, using placement / order, IDE0055 formatting, braces, modifiers, IDE0005/0051/0052/0059/0060, readonly fields), with `GenerateDocumentationFile`: tests IDE0005 20, IDE0055 4, IDE0060 1; src IDE0005 2, IDE0040 1, CS1574 1 (broken cref); migrations IDE0161 9, IDE0005 8.
- Line endings: index is all LF, working tree CRLF (`core.autocrlf=true`). With XML docs enabled, the build wrote `\r\n` into `openapi.json` descriptions from CRLF source files, so the drift check needs LF working trees first.

## Human decisions (Human Gate 1, 2026-12-04)
- Q1 CA1707 `none` for test projects only, written reason (underscored test names are the house style): **yes**.
- Q2 CA1716 `none` repo-wide, written reason (VB-keyword interop only; C#-only application, not a library): **yes**.
- Q3 `GenerateDocumentationFile=true` (needed for IDE0005 in the build) with CS1591 off (Microsoft's documented pairing); XML-doc summaries flow into `openapi.json` / `schema.d.ts` comments: **yes**.
- Migrations are generated code (`[**/Migrations/*.cs] generated_code = true`).
- Also requested at Gate 1: the human's `favicon.svg` as the browser icon (separate branch `feat/ui-favicon`, not mixed into the tooling diff).

## Review cycles (one tooling change each)

### Favicon — DONE (merged 2026-12-04, branch `feat/ui-favicon`)
`frontend/public/favicon.svg` (Vite copies it to the site root; Caddy serves it), linked from `frontend/index.html` and the Razor sign-in page `Pages/Account/Login.cshtml` (same origin behind Caddy / the Vite proxy).

### Cycle 1 — DONE (merged 2026-12-04, branch `feat/gates-1-eol`): line endings + OpenAPI drift check (AC-G.1, AC-G.2)
Quality record: `docs/quality/cycles/2026-12-04-feat-gates-1-eol.md` (audit passed, 3 nits, none a defect).

#### Cycle 1 outcome (read before cycle 2+)
- `.gitattributes` `* text=auto eol=lf`: every working tree is LF (renormalizing changed no content; the working tree was rewritten by deleting tracked files and `git checkout -- .`, because `git checkout-index -f -a` left CRLF files alone). XML-doc text in `openapi.json` is therefore identical on Windows and Linux, which cycle 3 (`GenerateDocumentationFile`) relies on.
- CI: the backend job fails if `openapi.json` differs after the build; the frontend job runs `generate-api` + build and fails if `schema.d.ts` / `routeTree.gen.ts` differ (`::error file=` names the file). Proven locally in the stale and fresh case. The first Linux proof is the post-merge pipeline (see the quality record). After any contract change, commit the regenerated `openapi.json` and `schema.d.ts`, or CI fails.

### Cycle 2 — DONE (merged 2026-12-04, branch `feat/gates-2-analyzers`): `AnalysisLevel latest-recommended` (AC-G.3, AC-G.5, AC-G.6)
Quality record: `docs/quality/cycles/2026-12-04-feat-gates-2-analyzers.md` (audit passed, 2 minor / 2 nits: two fixed, F1 deferred to the docs cycle, one not a defect).

#### Cycle 2 outcome (read before cycle 3+)
- `backend/.editorconfig` exists (`root = true`, C#-only sections, no `[*]`): `[*.cs]` CA1716 none, `[tests/**.cs]` CA1707 none, `[**/Migrations/*.cs]` `generated_code = true`. Cycle 3 adds its code-style rules to this file.
- Logging uses `[LoggerMessage]` partial methods (CA1848); new log calls must too.
- Case-insensitive site-name check is an interpolated `FromSql` (`lower(name) = lower({name})`, matches `ix_sites_name_lower`): Npgsql translates no analyzer-clean LINQ form (`ToLowerInvariant`, `string.Equals(.., OrdinalIgnoreCase)` fail at runtime). Use the same pattern for future case-insensitive lookups.
- Tests: "still blocked" checks use `BlockedRequest.WaitAsync`; the shared xUnit collection is `SharedApiDefinition` (name "Api"; CA1711 forbids a `Collection` suffix).
- `backend/.editorconfig` must be copied into the api image (`backend/src/CoreSuite.Api/Dockerfile`); any new build-config file at `backend/` root needs the same, or the CI `e2e` / deploy image build diverges from the local build (run 47291776494). Cycle 3's style rules live in the same file, so they apply in the image too.
- Docs-cycle item (audit F1): `docs/rules/01-backend-dotnet.md` must state that file downloads return plain `ActionResult` with `[ProducesResponseType]` metadata (`DocumentsController.Download`).

### Cycle 3 — CURRENT (branch `feat/gates-3-style`): `EnforceCodeStyleInBuild` + code-style rules (AC-G.4, AC-G.5, AC-G.6)
`EnforceCodeStyleInBuild`, `GenerateDocumentationFile` + CS1591 off (Q3); `.editorconfig` C#-only sections (no `[*]` section, so Prettier is unaffected) with the measured rule set at warning; fix the hits; regenerate `openapi.json` and `schema.d.ts`.

## Open items
- **Pipeline result of `feat/gates-2-analyzers`**: watched after the merge; recorded in its quality record and the index (commit with cycle 3's code).

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done) → ~~robustness cycle~~ (done, `docs/plans/2026-12-04-robustness.md`) → **gates cycle (this plan)** → architecture cycle (ArchUnitNET, approved package, five rules, baseline if needed) → docs cycle (promote conventions to `docs/rules/`, fix drifted rule text, `05-golden-sample.md`, AGENTS.md step 7a). Optimistic concurrency (`xmin`) applies from Slice 04 on for long-lived edit forms. Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

## Environment facts

- Frontend gates: `npm run lint && npm run type-check && npm run test && npm run build` (lint is type-aware, ~25 s). Since gates cycle 1 (LF working trees) `npm run build` no longer leaves a line-ending diff in `src/routeTree.gen.ts`; a real diff there is now a CI failure.
- Boundary rule: `frontend/eslint.config.js` (`eslint-plugin-boundaries`); fix violations by moving code to `features/<module>/shared/` or `src/api/`, never by exceptions. Cross-feature composition happens in route files (render prop pattern, see `routes/employees/$employeeId.tsx`).
- Browser E2E recipe: stop the human's stack (`docker compose -p human-resource-management stop`), `docker compose -p coresuite-e2e up -d --build`, wait for `https://localhost/api/health` = 200, `npm run e2e` with `ADMIN_EMAIL` / `ADMIN_PASSWORD` from `.env`, `down -v`, then `start` the human's stack. The human gave standing permission (2026-12-04) to stop and restart their stack for E2E; do it without asking.
- Backend `dotnet test` prints its summary in Chinese (`已通过!`, `失败`, `通过`): grep for those, not "Passed!".
- SonarCloud PR analysis still needs the project rebound to this repository (push-to-main analysis works).
- Main Session usage: before handing over at the end of a cycle, run `node scripts/session-usage.mjs <current session id prefix>` for the quality record's `Main | orchestrator` row (no `/cost` needed). When one session spans several cycles, subtract the previous cycle's figures.
- Data key rotation (none exists yet) must also recompute every `*_fingerprint` column: the backfill only fills NULLs (audit finding F4 of cycle 3b).
- E2E verifies the forwarded-headers trust behind Caddy (sign-in / sign-out need the forwarded scheme); run it whenever `ForwardedHeadersSetup`, `AuthSetup` or the Caddyfile changes.
- **IPv6 guard**: the site is IPv4 only (no AAAA record, Docker defaults, no `/etc/docker/daemon.json` on the VM). The compose network has no IPv6, so if an AAAA record is ever added, Docker's userland proxy would present every IPv6 visitor as the gateway address and they would share one rate-limit budget. Before adding an AAAA record, enable IPv6 on the compose network and repeat the PC + phone rate-limit test.
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
- Analyzer measurement recipe: `dotnet build backend/CoreSuite.slnx --no-incremental -p:AnalysisLevel=latest-recommended -p:EnforceCodeStyleInBuild=true -p:TreatWarningsAsErrors=false`, then deduplicate `file(line,col): warning ID` (the console summary repeats every warning). Building with `GenerateDocumentationFile=true` rewrites `openapi.json`: restore it after a measurement.
