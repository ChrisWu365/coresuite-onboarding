# Current Plan: none in progress (next: robustness cycle, needs Phase 1)

Status: no approved plan. Slice 03 was completed and archived on 2026-12-04 as `docs/plans/2026-12-04-slice-03-employees.md` (read its "Notes from cycle 1-4", "Cycle 5 progress and human decisions" and the environment facts: they still apply). Earlier archives: `docs/plans/2026-12-03-slice-02-candidate-flow.md`, `docs/plans/2026-12-03-slice-01-auth-sites-storage.md`.

Next step: Phase 1 (Plan) for the **robustness cycle** from the roadmap below, then Human Gate 1. Do not write production code before `APPROVED`.

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done 2026-12-04) → robustness cycle (typed `Result` errors + one shared mapping, `IExceptionHandler` for `DomainException`, router `defaultErrorComponent` / `notFoundComponent`, QueryClient retry defaults; **before Slice 04**) → gates cycle (`.gitattributes` eol, OpenAPI drift check in CI, `AnalysisLevel latest-recommended` + `EnforceCodeStyleInBuild` + `.editorconfig`, measure first) → architecture cycle (ArchUnitNET, approved package, five rules, baseline if needed) → docs cycle (promote conventions to `docs/rules/`, fix drifted rule text, `05-golden-sample.md`, AGENTS.md step 7a). Optimistic concurrency (`xmin`) applies from Slice 04 on for long-lived edit forms. Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

## Carried into the robustness cycle (from Slice 03 cycle 5, human 2026-12-04)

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
