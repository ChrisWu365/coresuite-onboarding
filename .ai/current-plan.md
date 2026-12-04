# Current Plan: none in progress

Previous archives (newest first): `docs/plans/2026-12-04-robustness.md` (its cycle outcomes and environment facts still apply; read the "Cycle 4 outcome" before touching auth, storage, rate limiting or forwarded headers), `docs/plans/2026-12-04-slice-03-employees.md`, `docs/plans/2026-12-03-slice-02-candidate-flow.md`, `docs/plans/2026-12-03-slice-01-auth-sites-storage.md`.

## Next

The **gates cycle** from the roadmap below. It has no Phase 1 plan yet: start with the pipeline check (AGENTS.md §4 Phase 4), read `docs/reviews/2026-12-04-architecture-assessment.md`, then draft the plan for Human Gate 1. Size the review cycles by the file rule in AGENTS.md §4 Phase 3 (about 10 hand-written production files each).

## Open items (do before or at the start of the next cycle)

- **Pipeline result of `feat/robustness-4-security`**: fill it into `docs/quality/cycles/2026-12-04-feat-robustness-4-security.md` and the row in `docs/quality/README.md` (if not already there), and commit with the next cycle's code.
- **Client-IP check on the VPS** (human + Main Session, from robustness cycle 4): confirm the VPS passes real client IPs to Caddy, or all visitors share one rate-limit budget. `dig AAAA <domain>`; if an AAAA record exists, check `ip6tables` in `/etc/docker/daemon.json` on the VPS; then 31 lookups with a fake portal token from one network → 429, while a phone on mobile data still opens a link. Record the result here.

## Follow-up roadmap (architecture review, APPROVED by the human 2026-12-04)

Source: `docs/reviews/2026-12-04-architecture-assessment.md` (read-only record; read it before planning any of these). Order: ~~Slice 03 cycle 5~~ (done 2026-12-04) → ~~robustness cycle~~ (done 2026-12-04, `docs/plans/2026-12-04-robustness.md`; typed `Result` errors + one shared mapping, `IExceptionHandler` for `DomainException`, router `defaultErrorComponent` / `notFoundComponent`, QueryClient retry defaults; **before Slice 04**) → gates cycle (`.gitattributes` eol, OpenAPI drift check in CI, `AnalysisLevel latest-recommended` + `EnforceCodeStyleInBuild` + `.editorconfig`, measure first) → architecture cycle (ArchUnitNET, approved package, five rules, baseline if needed) → docs cycle (promote conventions to `docs/rules/`, fix drifted rule text, `05-golden-sample.md`, AGENTS.md step 7a). Note: the robustness cycle was planned before Slice 04 and is done; next is the gates cycle. Optimistic concurrency (`xmin`) applies from Slice 04 on for long-lived edit forms. Each item gets its own Phase 1 plan and Human Gate 1 when it starts. When a plan is archived, carry this section into the next `.ai/current-plan.md`.

## Environment facts

- Frontend gates: `npm run lint && npm run type-check && npm run test && npm run build` (lint is type-aware, ~25 s). `npm run build` rewrites `src/routeTree.gen.ts` with line endings only: `git checkout` it before committing.
- Boundary rule: `frontend/eslint.config.js` (`eslint-plugin-boundaries`); fix violations by moving code to `features/<module>/shared/` or `src/api/`, never by exceptions. Cross-feature composition happens in route files (render prop pattern, see `routes/employees/$employeeId.tsx`).
- Browser E2E recipe: stop the human's stack (`docker compose -p human-resource-management stop`), `docker compose -p coresuite-e2e up -d --build`, wait for `https://localhost/api/health` = 200, `npm run e2e` with `ADMIN_EMAIL` / `ADMIN_PASSWORD` from `.env`, `down -v`, then `start` the human's stack. The human gave standing permission (2026-12-04) to stop and restart their stack for E2E; do it without asking.
- Backend `dotnet test` prints its summary in Chinese (`已通过!`, `失败`, `通过`): grep for those, not "Passed!".
- SonarCloud PR analysis still needs the project rebound to this repository (push-to-main analysis works).
- Main Session usage: before handing over at the end of a cycle, run `node scripts/session-usage.mjs <current session id prefix>` for the quality record's `Main | orchestrator` row (no `/cost` needed). When one session spans several cycles, subtract the previous cycle's figures.
- Data key rotation (none exists yet) must also recompute every `*_fingerprint` column: the backfill only fills NULLs (audit finding F4 of cycle 3b).
- E2E verifies the forwarded-headers trust behind Caddy (sign-in / sign-out need the forwarded scheme); run it whenever `ForwardedHeadersSetup`, `AuthSetup` or the Caddyfile changes.
- Models: Sonnet for sub-agents; pass `model: "sonnet"` when spawning `code-auditor`.
