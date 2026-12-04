# Quality record: Gates cycle 3 (`feat/gates-3-style`)

- **Date merged**: 2026-12-04
- **Plan**: archived as `docs/plans/2026-12-04-gates.md`
- **Scope**: `EnforceCodeStyleInBuild` and `GenerateDocumentationFile` (CS1591 off) in `backend/Directory.Build.props`; the measured code-style rule set at warning in `backend/.editorconfig` (C#-only); every hit fixed, none suppressed; `openapi.json` / `schema.d.ts` regenerated with XML-doc descriptions.
- **ACs**: AC-G.4, AC-G.5, AC-G.6 (tooling ACs in the plan file; no slice doc)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | pipeline check, delegation, schema regen, gate re-run, audit fix F3 | 2 min 33 s active (26 min wall) | 7,715 / 48,021 / 1,221,105 | 14 |
| Sub | `backend-dev` | Sonnet | implementation + full gates + Docker build | 15 min 55 s | 60,843 | 33 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 34 s | 28,688 | 5 |

## Fixes by finding

- IDE0005 unused usings: 23 in tests, 2 in src (`EmployeeSiteQueries.cs`, `SetSiteActive.cs`), removed by build-output line number (`dotnet format style` rewrote 159 files and broke the build, so it was reverted and not used).
- IDE0060: `EmployeeSiteKit.NewSiteAsync` lost its unused `this ApiFactory factory` parameter; callers now `admin.NewSiteAsync()`.
- IDE0055 (4, tests): one object initializer reflowed. 14 further src IDE0055 hits were CRLF artifacts and disappeared with `end_of_line = lf` in `[*.cs]`.
- IDE0040: redundant `public` on an interface constant in `IFileStorageService.cs` (still public).
- CS1574: broken cref in `ProtectedField.cs` fixed.
- Migrations: IDE0161 / IDE0005 hits gone as generated code (cycle 2 setting).

## Deviations from the plan

- **New `OpenApiLineEndings.cs` + `Program.cs` wiring**: with XML docs, the compiler writes multi-line descriptions with the build machine's newline, so Windows produced `\r\n` in `openapi.json` and the Linux CI drift check would fail (proven in an `sdk:10.0` container). Schema and operation transformers normalize to LF; the Linux build is byte-identical to Windows. Reviewed by the human at Gate 2.
- **`end_of_line = lf` in `[*.cs]`**: matches the cycle 1 `.gitattributes`; without it Windows builds report false IDE0055 hits and `dotnet format` converts to CRLF.

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | nit | `backend/.editorconfig` (formatting group) | `csharp_prefer_braces = true:warning` and `IDE0011.severity = warning` overlap | not a defect: the `:warning` suffix on an option is not reliably honored by the build; the explicit `dotnet_diagnostic` severity is what makes the build fail, the option sets the preferred value |
| F2 | nit | `OpenApiLineEndings.cs:15-24` | Parameter, request-body and response descriptions are not normalized | not a defect: no endpoint has a multi-line parameter/response doc today (none appear in `openapi.json`); if one is added, the CI drift check fails and names the file, so it cannot slip through |
| F3 | nit | `CandidateResponses.cs:80` | `<see cref="SubmissionUrl"/>` rendered as "string CandidateLinkResponse.SubmissionUrl" in the API contract | fixed (Main Session: `<c>SubmissionUrl</c>`; rebuilt 0 warnings, schema regenerated, type-check clean) |

## Diff size

From `node scripts/diff-size.mjs` on `be8724b^1..be8724b` (backfilled 2026-12-05).

| Category | Files | Lines + / − |
|---|---|---|
| production | 9 | +67 / −6 |
| tests | 21 | +56 / −75 |
| generated | 2 | +44 / −11 |
| docs | 6 | +168 / −51 |

Hand-written production files: 9 (within the limit of about 10).

## Time

From `node scripts/session-usage.mjs cca502ad` (backfilled 2026-12-05).

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 36 min 4 s | 5 min 5 s | 4 min 30 s | 26 min 28 s |

Longest Main Session tool calls:
- 0 min 16 s: Bash: Find pipeline run for merge
- 0 min 16 s: Bash: Fix cref text, rebuild, regenerate schema, verify
- 0 min 6 s: Bash: Review new transformer, regenerate frontend schema

Speed-ups for the next cycle: not assessed (backfilled).

## Changes to existing tests

No assertion changed. Removed unused usings, one initializer reflowed, and `factory.NewSiteAsync(admin[, active])` → `admin.NewSiteAsync([active])` at every call site (the helper body never used `factory`; behaviour identical, audit confirmed 1:1 mapping).

## AC coverage

- AC-G.4: a temporary block-scoped namespace in `IFileStorageService.cs` failed `dotnet build -warnaserror` with `error IDE0161`; a temporary `using System.Xml;` in `SiteLocks.cs` failed with `error IDE0005` (both reverted). The image build copies `.editorconfig` and `Directory.Build.props`, so CI's image build enforces the same rules; local `docker build` green.
- AC-G.5: the only `NoWarn` is the approved CS1591 with its reason; the audit found no `#pragma`, `SuppressMessage` or severity downgrade.
- AC-G.6: all existing tests pass with unchanged assertions.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 339 unit / 391 integration passed |
| Frontend lint, type-check, tests, build | 327 tests passed |
| Browser E2E | not run locally (no user-facing flow changed); runs in CI |
| Pipeline on `main` | run 47305159795 **success** (backend, frontend, e2e, sonar, deploy); first Linux proof that `openapi.json` with XML docs matches the Windows build |

## Human decisions at the gates

Gate 1 (2026-12-04): plan APPROVED (Q3 applies to this cycle). Gate 2 (2026-12-04): APPROVED, including the `OpenApiLineEndings` deviation.
