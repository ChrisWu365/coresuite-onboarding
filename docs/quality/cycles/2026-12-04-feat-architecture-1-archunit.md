# Quality record: Architecture cycle 1 (`feat/architecture-1-archunit`)

- **Date merged**: 2026-12-04
- **Plan**: archived as `docs/plans/2026-12-04-architecture.md`
- **Scope**: ArchUnitNET (`TngTech.ArchUnitNET.xUnit` 0.13.5, approved test-only package) in `CoreSuite.UnitTests` with five architecture rules (`ArchitectureTests.cs`); the two measured violations fixed in production code, no baseline.
- **ACs**: AC-A.1 to AC-A.9 (tooling ACs in the plan file; no slice doc)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | pipeline check, Phase 1 measurement, delegation, audit fixes F1 / F2 with probe proof, gate re-run | 10 min 43 s active (52 min wall) | 20,507 / 77,434 / 2,265,855 | 21 |
| Sub | `backend-dev` | Sonnet | implementation + AC-A.7 proofs + full gates | 11 min 54 s | 69,950 | 27 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 37 s | 29,121 | 4 |

## Fixes by finding (measurement at Human Gate 1)

- Rule 4: `CandidateReviewRunner` (area-shared) injected `GetCandidateHandler`. The detail load moved verbatim into the area-shared extension `HrDbContext.LoadCandidateDetailAsync` (`Features/Candidates/CandidateDetailQuery.cs`); `GetCandidateHandler` and the runner both call it.
- Rule 5: `CandidateToken` used `Microsoft.AspNetCore.WebUtilities.WebEncoders`; now `System.Buffers.Text.Base64Url.EncodeToString` (same unpadded base64url, 43 chars).

## Deviations from the plan

- **Rule 4 composition root**: the module's `DependencyInjection` type (and its compiler-generated nested types) may reference handlers, because it registers every one of them. AC-A.4 names only the slice and the area's controller. Presented at Human Gate 2 and approved.
- **Rules 2 and 3 failure proof (AC-A.7)**: project references make a real violation uncompilable, so each rule was proven by temporarily pointing it at a namespace pair that does have a dependency (sub-namespaces of Hr as "modules"; `Microsoft.AspNetCore.*` as the forbidden target of SharedKernel). Rules 1, 4 and 5 were proven with real injected violations.

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | must-fix | `backend/tests/CoreSuite.UnitTests/ArchitectureTests.cs:135-137` | Rule 4 exempted every type in the bare module namespace (`HrDbContext`, `PersonEmails`, `WorkCalendar`, ...), a loophole for exactly the leak AC-A.4 forbids | fixed (Main Session: exemption narrowed to `CoreSuite.Modules.<M>.DependencyInjection(+nested)`; a temporary `CoreSuite.Modules.Hr.ArchProbe` taking `GetCandidateHandler` failed the rule, removed, rule green) |
| F2 | nit | `ArchitectureTests.cs` rules 1, 3, 5 | Subject predicates written twice (non-empty assert and `Check`), could drift | fixed (Main Session: one local per rule used for both) |
| F3 | nit | `CandidateDetailQuery.cs:8` | Class has no `<summary>` | not a defect: an internal static holder of one extension method, and the method is documented; the repo does not require class summaries (CS1591 off) |

## Diff size

From `node scripts/diff-size.mjs` on `68a31d2^1..68a31d2` (backfilled 2026-12-05).

| Category | Files | Lines + / − |
|---|---|---|
| production | 5 | +36 / −24 |
| tests | 2 | +145 / −0 |
| generated | 0 | +0 / −0 |
| docs | 6 | +164 / −7 |

Hand-written production files: 5 (within the limit of about 10).

## Time

From `node scripts/session-usage.mjs 5d2de2ca` (backfilled 2026-12-05).

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 3 min | 12 min 34 s | 29 min 31 s | 21 min 16 s |

Longest Main Session tool calls:
- 2 min 4 s: Bash: Narrow R4 exemption, dedupe predicates, run backend gates
- 1 min 30 s: Bash: Inspect CandidateReviewRunner usage, token encoding, and package versions
- 1 min 12 s: Bash: Run frontend lint, type-check, tests, build

Speed-ups for the next cycle: not assessed (backfilled).

## Changes to existing tests

None. The token format is already asserted by `CandidateTests.The_token_is_32_random_bytes_in_base64url_and_only_its_hash_is_kept` and passes unchanged.

## AC coverage

- AC-A.1 to AC-A.5: one `[Fact]` per rule in `ArchitectureTests.cs`; each seen failing (AC-A.7), messages name the offending type (e.g. `CoreSuite.Api.Auth.ConnectController does depend on "CoreSuite.Modules.Hr.HrDbContext"`).
- AC-A.6: `Assert.NotEmpty` on every subject set (rule 2 also asserts at least two modules); ArchUnitNET 0.13.5's `Check` also fails on an empty subject (checked with `^Nope$`).
- AC-A.8: behaviour unchanged, all candidate integration tests pass.
- AC-A.9: all existing tests pass with unchanged assertions.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors (`--no-incremental`) |
| Backend tests | 344 unit / 391 integration passed |
| Frontend lint, type-check, tests, build | 327 tests passed (no frontend change) |
| Browser E2E | not run locally (no user-facing flow changed); runs in CI |
| Pipeline on `main` | run 47315000597 **success** (backend, frontend, e2e, sonar, deploy) |

## Human decisions at the gates

Gate 1 (2026-12-04): plan APPROVED; Q1 rule 4 also bars area-shared code from using a slice handler, Q2 Identity excluded from rule 5, Q3 no baseline mechanism. Gate 2 (2026-12-04): APPROVED, including the composition-root deviation.
