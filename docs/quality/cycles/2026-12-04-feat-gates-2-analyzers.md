# Quality record: Gates cycle 2 (`feat/gates-2-analyzers`)

- **Date merged**: 2026-12-04
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-gates.md`)
- **Scope**: `AnalysisLevel latest-recommended` in `backend/Directory.Build.props`; `backend/.editorconfig` with only the human-approved settings (CA1707 off in tests, CA1716 off, migrations as generated code); every other finding fixed, none suppressed.
- **ACs**: AC-G.3, AC-G.5, AC-G.6 (tooling ACs in the plan file; no slice doc)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | pipeline check, delegation, gate re-run, audit fixes F4/F5 | 4 min 25 s active (18 min wall) | 8,220 / 50,479 / 1,153,638 | 14 |
| Sub | `backend-dev` | Sonnet | implementation + full gates | 11 min 43 s | 65,225 | 33 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 49 s | 32,058 | 4 |

## Fixes by finding

- CA1848 (4): `[LoggerMessage]` source-generated methods in `Login.cshtml.cs`, `CandidateLinkService`, `CandidateDocumentStore`, `IdentitySeeder` (templates and levels unchanged).
- CA1871 (3): the upload handlers read `request.DocumentTypeId ?? throw ...` into a local instead of `ThrowIfNull` on a nullable struct.
- CA1822 `DocumentsController.Download`: real defect fixed; not-found now goes through the shared `ToProblem` mapping instead of a hard-coded 404 (contract unchanged, `openapi.json` no diff).
- CA1304/CA1311/CA1862 `SiteRules.cs`: Npgsql cannot translate any analyzer-clean LINQ form (`ToLowerInvariant`, `string.Equals(..., OrdinalIgnoreCase)` both fail at runtime), so the duplicate-name check is an interpolated (parameterized) `FromSql` with `lower(name) = lower(@name)`, the same expression as the `ix_sites_name_lower` unique index, following `CandidateLocks`.
- Tests: CA2027 (9) through one helper `BlockedRequest.WaitAsync`; CA1305 (5) invariant culture; CA1822 (2) `static`; CA1711 `ApiCollection` renamed `SharedApiDefinition` (collection name "Api" unchanged; ~55 files touched by the rename).

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | minor | `docs/rules/01-backend-dotnet.md:8` | The rule demands `ActionResult<TResponse>`, which a file download cannot return; `Download` returns plain `ActionResult` with `[ProducesResponseType]` metadata | deferred → docs cycle (rule text gets the file-download exception) |
| F2 | nit | three upload handlers | `ArgumentNullException` would be more precise than `ArgumentException` | not a defect: the validators reject a null `DocumentTypeId` before the handler, the throw is an unreachable guard, and `ArgumentException` is the base type of the old exception |
| F3 | minor | `IdentitySeeder.cs:38` | `LogNoAdminSeeded` declared between public and private members, away from its caller | fixed (moved next to the other private members) |
| F4 | nit | `DocumentsController.cs:13-14` | Over-long comment line | fixed (re-wrapped) |

## Diff size

From `node scripts/diff-size.mjs` on `eee7dba^1..eee7dba`, `a4cdff7^1..a4cdff7` (backfilled 2026-12-05).

| Category | Files | Lines + / − |
|---|---|---|
| production | 12 | +54 / −29 |
| tests | 62 | +96 / −75 |
| generated | 0 | +0 / −0 |
| docs | 8 | +87 / −7 |

Hand-written production files: 12 (over the limit of about 10; 11 files in the analyzer cycle, which the gates plan sized as one tooling change (`docs/plans/2026-12-04-gates.md`), plus 1 in the follow-up fix `fix/gates-2-docker-editorconfig`).

## Time

From `node scripts/session-usage.mjs e27ccfe3` (backfilled 2026-12-05).

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 31 min | 10 min 25 s | 16 min 11 s | 1 h 5 min |

Longest Main Session tool calls:
- 1 min 17 s: Bash: (no description)
- 0 min 50 s: Bash: (no description)
- 0 min 23 s: Bash: (no description)

Speed-ups for the next cycle: not assessed (backfilled).

## Changes to existing tests

No assertion changed. Mechanical edits only: `Task.WhenAny(request, Task.Delay(...))` replaced by `BlockedRequest.WaitAsync` (same delays, the `Assert.False(request.IsCompleted, ...)` lines unchanged), `CultureInfo.InvariantCulture` added, two helpers made `static`, collection definition renamed.

## AC coverage

- AC-G.3: a temporary `int.Parse("1")` in `Login.cshtml.cs` failed `dotnet build -warnaserror` with `error CA1305` (reverted). CI's `-warnaserror` backend job enforces it on every run.
- AC-G.5: `backend/.editorconfig` holds only the three approved settings, each with a reason; the audit grep found no `#pragma`, `SuppressMessage` or `NoWarn`.
- AC-G.6: all existing tests pass with unchanged assertions (counts below).

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 339 unit / 391 integration passed |
| Frontend lint, type-check, tests, build | 327 tests passed (frontend unchanged) |
| Browser E2E | not run (no user-facing flow changed); runs in CI |
| Pipeline on `main` | run 47291776494 **failure**: `e2e` (the api Dockerfile did not copy `backend/.editorconfig`, so CA1716 fired inside the image build; a gap in the local gates, which do not build the image) and `sonar` (SonarCloud CE task FAILED with an HTTP 500 from its architecture endpoint, server side). Fixed on `fix/gates-2-docker-editorconfig` (Dockerfile copies `.editorconfig`; local `docker build` green). Run 47293121030: backend, frontend, e2e **success**; `sonar` failed twice (attempt 1 CE task FAILED, attempt 2 `POST /api/ce/submit` failed), each time alongside HTTP 500s from SonarCloud's architecture / SCA / A3S endpoints: not a code finding. Root cause found by the human: the SonarCloud user had lost project permissions; the human re-granted them. Attempt 3: all five jobs **success** (sonar quality gate passed, deployed) |

## Human decisions at the gates

Gate 1 (2026-12-04): plan APPROVED (Q1, Q2 apply to this cycle). Gate 2 (2026-12-04): APPROVED.
