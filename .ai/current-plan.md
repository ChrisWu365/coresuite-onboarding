# Current Plan: none in progress (next: robustness cycle, needs Phase 1)

Status: no approved plan. Slice 03 was completed and archived on 2026-12-04 as `docs/plans/2026-12-04-slice-03-employees.md` (read its "Notes from cycle 1-4", "Cycle 5 progress and human decisions" and the environment facts: they still apply). Earlier archives: `docs/plans/2026-12-03-slice-02-candidate-flow.md`, `docs/plans/2026-12-03-slice-01-auth-sites-storage.md`.

Next step: Phase 1 (Plan) for the **robustness cycle** from the roadmap below, then Human Gate 1. Do not write production code before `APPROVED`.

## Acceptance Criteria baseline (2026-12-04, branch `feat/acceptance-criteria-1`)

- Rule added: AGENTS.md §4 Phase 1 (ACs `CONFIRMED` in the slice doc before design; 3-5 clarifying questions) and Phase 2 (every AC maps to a test); `docs/rules/03-verification.md` §6 (AC IDs in test names / `[Trait("AC", …)]`, Human Gate 2 lists AC → tests, gaps tracked as `GAP-NN.n`).
- Slices 01-03: `## Acceptance Criteria` sections reverse-engineered from code and tests (26 / 34 / 29 ACs, 14 / 13 / 11 gaps), status `CONFIRMED` (human, 2026-12-04). **Human decision: all Medium gaps are scheduled into the robustness cycle**; Low gaps are deferred (not accepted, not scheduled). Medium gaps: site deactivation with active assignments (GAP-01.2 = GAP-03.1), unknown site on assign returns 409 (GAP-03.2), assignment date cross-checks (GAP-03.3), missing / corrupt stored file mapping (GAP-01.7), storage size cap (GAP-01.8), link expiry not extended on ChangesRequested (GAP-02.2), duplicate candidate / employee email (GAP-02.5), public rate limiting (GAP-02.1), untested lockout / `invalid_grant` (GAP-01.4), no token revocation on sign-out (GAP-01.5).
- Slices 04-06: ACs drafted and `CONFIRMED` with the human's answers (H&S via emailed token link; new version re-targets prior assignees, only the current version counts; contract expiry is a lazy `ExpiresAt` check; offboarding allowed from `OnboardingInProgress`). Default not asked: a contract is created directly in `ReadyToSend`.
- The robustness cycle's Phase 1 should start from these ACs and include the gaps the human schedules.

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done 2026-12-04) → robustness cycle (typed `Result` errors + one shared mapping, `IExceptionHandler` for `DomainException`, router `defaultErrorComponent` / `notFoundComponent`, QueryClient retry defaults; **before Slice 04**) → gates cycle (`.gitattributes` eol, OpenAPI drift check in CI, `AnalysisLevel latest-recommended` + `EnforceCodeStyleInBuild` + `.editorconfig`, measure first) → architecture cycle (ArchUnitNET, approved package, five rules, baseline if needed) → docs cycle (promote conventions to `docs/rules/`, fix drifted rule text, `05-golden-sample.md`, AGENTS.md step 7a). Optimistic concurrency (`xmin`) applies from Slice 04 on for long-lived edit forms. Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

## Carried into the robustness cycle (from Slice 03 cycle 5, human 2026-12-04)

- **Medium AC gaps (human, 2026-12-04)**: GAP-01.2 / GAP-03.1 (site deactivation with active assignments: the business rule needs a Phase 1 question), GAP-03.2 (unknown site on assign → 404), GAP-03.3 (assignment date cross-checks), GAP-01.7 (missing / corrupt stored file → defined status), GAP-01.8 (size cap inside the storage service), GAP-02.2 (link expiry on ChangesRequested), GAP-02.5 (duplicate candidate / employee email), GAP-02.1 (public endpoint rate limiting), GAP-01.4 (lockout / `invalid_grant` tests), GAP-01.5 (token revocation on sign-out). GAP-01.1 / GAP-03.5 (last-write-wins) stay with the roadmap's `xmin` item from Slice 04. Expect to split the cycle into several review cycles; each gap becomes new ACs in its slice doc at Human Gate 1.

- Candidate detail shows Retry on a 404: `CandidateApiError` has no `status`. Give it a `status` (like `EmployeeApiError`), hide Retry on 404, and decide a "Candidate not found" text with the human.
- Frontend error classes: `src/api/documents-api.ts` throws `CandidateApiError` for any document download; `src/api/site-api-error.ts` does not extend `ApiFieldError`. Fold both into the typed-error / shared-mapping work.
- QueryClient retry defaults: the Retry tests wait up to 10 s because of the default 3 retries (`src/test/render-app.tsx` shares the client); set test and app retry defaults deliberately.

## Environment facts

- Frontend gates: `npm run lint && npm run type-check && npm run test && npm run build` (lint is type-aware, ~25 s). `npm run build` rewrites `src/routeTree.gen.ts` with line endings only: `git checkout` it before committing.
- Boundary rule: `frontend/eslint.config.js` (`eslint-plugin-boundaries`); fix violations by moving code to `features/<module>/shared/` or `src/api/`, never by exceptions. Cross-feature composition happens in route files (render prop pattern, see `routes/employees/$employeeId.tsx`).
- Browser E2E recipe: stop the human's stack (`docker compose -p human-resource-management stop`), `docker compose -p coresuite-e2e up -d --build`, wait for `https://localhost/api/health` = 200, `npm run e2e` with `ADMIN_EMAIL` / `ADMIN_PASSWORD` from `.env`, `down -v`, then `start` the human's stack. In auto mode the permission classifier denied the stop on 2026-12-04; ask the human to run it with `!` or to allow it.
- Backend `dotnet test` prints its summary in Chinese (`已通过!`, `失败`, `通过`): grep for those, not "Passed!".
- SonarCloud PR analysis still needs the project rebound to this repository (push-to-main analysis works).
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
