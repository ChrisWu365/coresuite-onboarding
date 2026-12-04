# Quality record: Gates cycle 1 (`feat/gates-1-eol`) + favicon (`feat/ui-favicon`)

- **Date merged**: 2026-12-04
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-gates.md`)
- **Scope**: `.gitattributes` `* text=auto eol=lf` with a renormalized working tree; CI fails when the committed `openapi.json`, `schema.d.ts` or `routeTree.gen.ts` is stale. Requested by the human at Gate 1: the human's `favicon.svg` as the browser icon of the SPA and the sign-in page (own branch, own commit).
- **ACs**: AC-G.1, AC-G.2 (tooling ACs in the plan file; no slice doc)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | Phase 1 measurement + plan, both branches (implemented directly: config only) | 15 min 37 s active (28 min wall) | 33,232 / 88,373 / 4,421,682 | 51 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 19 s | 23,169 | 4 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | nit | `backend/src/CoreSuite.Api/Pages/Account/Login.cshtml:8` | `/favicon.svg` 404s when the sign-in page is opened directly on the API port 5080 | not a defect: the sign-in page is only reached through Caddy (prod) or the Vite proxy (dev, port 5173), both of which serve the icon |
| F2 | nit | `frontend/index.html:6` | A browser probing `/favicon.ico` gets the SPA `index.html` fallback | not a defect: every supported browser uses the `<link rel="icon">` |
| F3 | nit | `.github/workflows/ci-cd.yml` (frontend drift step) | `git diff` ignores untracked files | not a defect: both files are tracked, and deleting a tracked file shows up in `git diff` as a deletion |

## Diff size

From `node scripts/diff-size.mjs` on `010d52d^1..010d52d`, `e68a384^1..e68a384` (backfilled 2026-12-05).

| Category | Files | Lines + / − |
|---|---|---|
| production | 5 | +27 / −1 |
| tests | 0 | +0 / −0 |
| generated | 0 | +0 / −0 |
| docs | 8 | +132 / −17 |

Hand-written production files: 5 (within the limit of about 10).

## Time

From `node scripts/session-usage.mjs 484aba61` (backfilled 2026-12-05).

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 3 min | 18 min 27 s | 37 min 58 s | 7 min 9 s |

Longest Main Session tool calls:
- 3 min 36 s: Bash: Frontend lint, type-check, tests, build, verify favicon in dist
- 3 min 28 s: Bash: Run all quality gates on cycle 1 branch
- 2 min 24 s: Bash: Backend zero-warning build and tests

Speed-ups for the next cycle: not assessed (backfilled).

## Changes to existing tests

None.

## AC coverage

Tooling ACs are proven by CI steps, not by unit tests:
- AC-G.1: after the renormalization, `git ls-files --eol` shows 451 `i/lf w/lf` and 2 `i/none` (no-trailing-newline) files. A backend build, `npm run generate-api` and `npm run build` left the tree clean on Windows. The CI drift steps prove the same on Linux on every run.
- AC-G.2: the two drift step scripts, run locally against a stale `openapi.json` and a stale `schema.d.ts`, exited 1 with `::error file=...` annotations. With fresh files they pass.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 339 unit / 391 integration passed |
| Frontend lint, type-check, tests, build | 327 tests passed; `dist/favicon.svg` and the icon `<link>` present |
| Browser E2E | not run locally (no flow changed); runs in CI |
| Pipeline on `main` | run 47285698050, success (all five jobs; the drift steps passed on Linux with fresh files, completing AC-G.1 / AC-G.2) |

## Human decisions at the gates

Gate 1 (2026-12-04): plan APPROVED with Q1-Q3 = yes. Added the favicon request. Gate 2 (2026-12-04): APPROVED; merged without a pre-merge PR run.
