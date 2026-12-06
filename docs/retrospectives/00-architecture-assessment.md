# Architecture Assessment & Rule Improvement Proposal — 2026-12-04

Status: **APPROVED by the human on 2026-12-04 (all recommendations).** Read-only record of the review taken after Slice 03 cycle 4; do not edit. Progress is tracked in `.ai/current-plan.md` ("Follow-up roadmap"), and conventions this review introduces move into `docs/rules/` as each cycle lands.

Scope: `AGENTS.md`, `docs/rules/01`-`04`, and the codebase at commit `03e97b0` (Slice 03 cycle 4 merged).

## Decisions (human, 2026-12-04)

- All recommendations below are approved, in the proposed order.
- **ArchUnitNET** is approved as a test-only NuGet package (`CoreSuite.UnitTests`).
- **Optimistic concurrency** (`xmin` token → 409 "changed by someone else, reload") applies from Slice 04 onwards to long-lived edit forms where a lost update matters (contracts first). Short state transitions keep pessimistic row locks. Existing Slice 03 profile / site edits stay last-write-wins unless a later decision changes them.
- The **robustness cycle runs before Slice 04**, so contracts start on the typed error model.

## Summary

The foundation is stronger than most half-built projects: strict compilers on both sides, generated API types, real-database tests, explicit row locks, and an audited state machine. The main gaps:

1. The error model: string-matched `Result` errors, mapped by four hand-written controller copies.
2. No frontend error boundary.
3. Durable conventions live in plan files instead of `docs/rules/`.

Legend: ✅ in place · ⚠️ partial · ❌ missing.

## 1. Static analysis & quality gates

| Practice | State | Evidence |
|---|---|---|
| Nullable reference types | ✅ | `backend/Directory.Build.props`: `<Nullable>enable</Nullable>` for all projects |
| Warnings as errors | ✅ | `<TreatWarningsAsErrors>true` plus the CI `-warnaserror` build |
| .NET analyzers | ⚠️ | Built-in NetAnalyzers at the default level (few rules). No `AnalysisLevel`, no `EnforceCodeStyleInBuild`, no `.editorconfig` |
| SonarAnalyzer.CSharp | ⚠️ by design | Not a package. SonarCloud in CI is the gate; SonarQube for IDE gives local feedback (`03-verification.md` §5) |
| TypeScript strict | ✅ | `tsconfig.app.json`: `strict`, `noUncheckedIndexedAccess`, `noUnused*` |
| ESLint + react-hooks | ⚠️ | No ESLint yet. Approved and scheduled as Slice 03 cycle 5 |

**Recommendations**

- Add `<AnalysisLevel>latest-recommended</AnalysisLevel>` and `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>` to `Directory.Build.props`, plus a root `.editorconfig`. No new package. Warnings are already errors, so measure the count per rule first (see §4).
- Do not add SonarAnalyzer.CSharp as a NuGet package: it would run the same rules on every build and slow it. SonarCloud and the IDE plugin already cover it.
- The dependency direction is enforced only by project references (SharedKernel → nothing, Hr ↛ Identity). Write it down as a rule as well.

## 2. Contracts & layering

| Practice | State | Evidence |
|---|---|---|
| OpenAPI → TypeScript | ✅ | `openapi.json` is generated at build. `npm run generate-api` writes `schema.d.ts`. Hand-written payload types are a red line |
| Drift check in CI | ❌ | Nothing fails if `openapi.json` or `schema.d.ts` is stale. The red line relies on people remembering |
| Contract tests | ⚠️ | `OpenApiContractTests.cs` checks a few endpoints by hand |
| Backend layering | ✅ by design | Modular monolith with vertical slices. N-layer is prohibited, so "layer skipping" mostly does not apply. The real boundaries are module ↔ module and controller ↔ handler |
| Architecture tests | ❌ | Boundaries are held by project references and review only |
| Server state vs UI | ✅ mostly | `*-api.ts` modules, query key factories, TanStack Query. One leak: `components/layout/user-panel.tsx` imports the API client directly |

**Recommendations**

- **CI drift gate**: after the backend build and `npm run generate-api`, run `git diff --exit-code -- backend/src/CoreSuite.Api/openapi.json frontend/src/api/schema.d.ts`. First add `.gitattributes` rules (`*.json text eol=lf`, `*.ts text eol=lf`): the CRLF-only noise on generated files would otherwise trip the check.
- **ArchUnitNET** (IL-level dependencies; NetArchTest's original package is effectively unmaintained) in `CoreSuite.UnitTests`, with about five rules:
  1. Controllers do not depend on any `DbContext`.
  2. Module A does not depend on module B, except through a public `I*Queries` interface.
  3. SharedKernel does not depend on any module.
  4. A feature slice does not depend on another slice's handler.
  5. Domain entities do not depend on ASP.NET Core.
- **Frontend**: cycle 5's ESLint config also forbids importing `@/api/client` outside `*-api.ts` files and `src/api/`.

## 3. Robustness & cross-cutting concerns

| Practice | State | Evidence |
|---|---|---|
| Global exception handling / ProblemDetails | ⚠️ | `Program.cs` has `AddProblemDetails`, `UseExceptionHandler` and `UseStatusCodePages`. There is no `IExceptionHandler` for `DomainException`: 8 handlers catch it themselves, and a stray one becomes a 500 |
| Consistent API errors | ❌ | `Result` carries a message string only. Four `ToActionResult` copies (Candidates, Portal, Employees, Sites) map errors by comparing message text (`result.Error == SiteErrors.NotFound`). They disagree: a Sites 409 sits under `errors.name`, an Employees 409 under `errors.status`. Each new error needs a hand-written branch |
| React error boundary | ❌ | `createRouter({ routeTree })` has no `defaultErrorComponent` and no `notFoundComponent`; only `auth/callback` has an `errorComponent`. A render crash shows a blank screen |
| QueryClient defaults | ⚠️ | `new QueryClient()` with defaults, so pages disable retry on 404 one by one (`employee-detail-page.tsx:21`) |
| EF Core migration rules | ⚠️ | Migrations are applied at startup (`MigrateAsync`); `MigrationDataCleanupTests` exists. The rules themselves live only in plan-file notes |
| Concurrency | ⚠️ by decision | Pessimistic locking (`FOR UPDATE` / `FOR SHARE`), unique-index race catches, lock tests seen failing. No optimistic tokens; Slice 03 edits are last-write-wins by decision |

**Recommendations**

- **Typed errors (highest value).**
  - `Result` carries `Error(Kind: NotFound | Conflict | Validation | Forbidden, Code, Message, Field?)`.
  - One mapping in `AdminControllerBase.ToActionResult` (or a result filter) produces one fixed ProblemDetails shape: 404 bare; 409 under `errors.<field|status>`; 400 under `errors.<field>`.
  - An `IExceptionHandler` maps a stray `DomainException` to 409.
  - This removes the four copies and the string matching.
- **Router fallbacks**: a `defaultErrorComponent` (Retry and "go home") and a root `notFoundComponent`. These are TanStack Router's own error boundary, so no `react-error-boundary` package is needed.
- **QueryClient default `retry`** that never retries a 4xx. It replaces the per-page workarounds.
- **Optimistic concurrency where it matters**: the Npgsql `xmin` token → 409 → "changed by someone else, reload" for long-lived edit forms (approved from Slice 04). Keep row locks for short state transitions.
- **Migration rules** in `01-backend-dotnet.md`:
  - Changes are additive by default. A destructive change is split expand → migrate data → contract over two releases.
  - Review the generated SQL. One migration per slice change. Never edit an applied migration.
  - Hand-written SQL only for what EF cannot model.
  - Apply at startup (single node). Every migration has a Testcontainers test.

## 4. AI collaboration & incremental adoption

### Coverage of the current rules

| Covered in rules | Practised, but only in plan notes | Missing everywhere |
|---|---|---|
| Nullable, warnings as errors, Sonar gate | Error contract (404 / 409 `status` / 400 field) | Typed error model, global `IExceptionHandler` |
| Contract-first OpenAPI, no hand-written types | Lock technique and lock tests (`FOR NO KEY UPDATE`) | Frontend error boundary, QueryClient defaults |
| Vertical slices, module boundaries, Stateless, audit | Migration rules | OpenAPI drift check, architecture tests |
| Testcontainers, no InMemory, 401 / 403 / happy-path tests | E2E pitfalls (only in the archived Slice 02 plan; cycle 4's must-fix broke one) | Analyzer level, `.editorconfig`, line-ending policy |
| Frontend §4: boundaries, dates, load states | Test kits (`EmployeeTestKit`, `EmployeeSiteKit`) | A golden-sample pointer for agents |

**Rule text that does not match the code** (agents follow text literally, so wrong text costs more than missing text):

- `01-backend-dotnet.md` lists a "domain event dispatcher" in SharedKernel; none exists.
- It describes a slice as "Endpoint + Command + Validator + Handler"; the code has one controller per feature area.
- `03-verification.md` requires CsCheck, which is not installed. That is fine until there is a calculation engine; reword it to "when the first calculation engine arrives".

**Structural problem**: durable knowledge sits in `.ai/current-plan.md` (git-ignored) and in archived plans (read-only), so each cycle depends on the orchestrator pointing at the right notes. **Fix**: when a plan is archived, promote the convention-type "Notes from cycle N" items into `docs/rules/` (AGENTS.md §7, new step 7a).

### Boy Scout rule: ratchet, don't sweep

1. **New code meets every rule immediately.** This already holds for SonarCloud's new-code gate; extend it to every tool.
2. **Touched files are fixed in the same cycle**, but only for the rule the change involves. No drive-by reformatting: the ~122 Prettier differences wait for a dedicated, behaviour-free commit.
3. **Introduce tools by measuring first.** Count violations per rule, then:
   - under about 50 mechanical fixes → fix them all in one tooling cycle;
   - otherwise → keep an explicit list of existing violations and fail only on new ones (an ArchUnitNET baseline file; a per-rule `.editorconfig` severity with a removal date). The list only ever shrinks.
4. **No suppressions** (`eslint-disable`, `#pragma warning disable`, `[SuppressMessage]`) without a written reason and human approval at a gate. This is AGENTS.md §3.4; enforce it with ESLint `--report-unused-disable-directives`.
5. **One tooling change per cycle**, on its own branch, never mixed into a feature diff.

### Golden sample: Employees → site assignments, after polishing

- **Backend**: `Features/Employees/AssignSite`, `EndAssignment`, `Employees/EmployeeSite.cs`.
- **Frontend**: `features/hr/assignments/`, plus `employee-assignments.tsx` and `site-assignments.tsx`.

**Why this slice.** It is the newest code and was written under the current rules. It covers what most future slices need:
- an entity with guard methods, row locks, a unique-index race catch, and an audit row in the same save;
- all three error statuses (400 / 404 / 409) and concurrency tests seen failing;
- a frontend that follows §4: a pure form dialog fed by the page, load / empty states with Retry, the strict date rule, and shared key factories;
- the full test pyramid: unit, Testcontainers, a spec-level integration test, Vitest, and Playwright.

**Secondary references** (not the template):
- **Candidates** review / convert: the reference for `Stateless` workflows (Slice 04 contracts, Slice 06 lifecycle). Older and larger.
- **Sites**: too simple (plain CRUD) and has the inconsistent 409 key.

**Polish before designating it**:
1. Apply the typed error model and shared mapping. The current `EmployeesController.ToActionResult` is exactly the string matching that must not be copied.
2. Write `docs/rules/05-golden-sample.md`: a concern → file map (entity guard, lock, unique catch, audit, error mapping, test kit, dialog, query keys, E2E) for agents to read instead of the whole slice.
3. Make the ArchUnitNET and ESLint rules green on it.

## Approved roadmap (in order)

1. **Slice 03 cycle 5**: ESLint, boundaries and react-hooks, plus no direct `@/api/client` import outside the API layer.
2. **Robustness**: typed `Result` errors, shared mapping, `IExceptionHandler`, router error / not-found fallbacks, QueryClient retry defaults, across all four controllers. **Before Slice 04.**
3. **Gates**: `.gitattributes` line-ending rules, the OpenAPI drift check in CI, and the .NET analyzer level (measure, then fix or list).
4. **Architecture**: ArchUnitNET with five rules, baselined if needed.
5. **Docs**: promote the migration rules, error contract, lock technique and E2E pitfalls into `docs/rules/`; fix the drifted rule text; write `05-golden-sample.md`; add AGENTS.md step 7a. Docs only, so no pipeline run.
