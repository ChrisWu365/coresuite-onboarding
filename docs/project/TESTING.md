# Testing

## Strategy

- **Requirements first.** Each feature slice has numbered Given/When/Then acceptance criteria in [`docs/slices/`](../slices/), covering the happy path and the failure cases (validation, 401/403, not found, invalid transitions, concurrency). From slice 4 on they were confirmed before implementation, and each criterion was mapped to at least one test before the slice was accepted. For slices 1–3, the criteria were written after implementation and the gaps they revealed were scheduled as follow-up work. An AI code-audit pass checked this mapping; it is not an independent verification ([AI_ENGINEERING.md](AI_ENGINEERING.md)).
- **Real database.** Integration tests run against PostgreSQL in Testcontainers, not an in-memory provider, because the concurrency guarantees depend on real PostgreSQL behaviour: row locks, advisory locks, partial unique indexes and `xmin` concurrency.
- **The real stack for user flows.** Playwright runs against the complete Docker Compose stack, including Caddy, the real sign-in flow and Gotenberg.
- **No weakened assertions.** The project rules forbid deleting or loosening an existing assertion to make a suite pass ([`docs/rules/03-verification.md`](../rules/03-verification.md)).

## Suites

| Suite | Location | What it covers |
|---|---|---|
| Backend unit (xUnit) | `backend/tests/CoreSuite.UnitTests` | Entities and state machines, validators, encryption, file rules, email metering. Property-based tests with CsCheck. Architecture rules with ArchUnitNET. |
| Backend integration (xUnit, Testcontainers) | `backend/tests/CoreSuite.IntegrationTests` | The HTTP API end to end: authorisation on every admin route, each state transition and refusal, concurrent requests and lock behaviour, encryption at rest, rate limits, file upload rules, log privacy, telemetry export with dead endpoints |
| Frontend unit (Vitest, Testing Library) | `frontend/src/**/*.test.ts(x)` | Components, forms, hooks and route behaviour |
| End-to-end (Playwright) | `frontend/e2e` (17 specs) | Sign-in, candidate invitation and portal, agreement signing, H&S induction and quiz, activation, employees and sites, contracts and templates, offboarding, email templates and outbox, dashboard |
| Infrastructure scripts (`node --test`) | `scripts/`, `deploy/` | Compose file rules, environment rendering, observability configuration, the deploy helper |

## Running them

```bash
dotnet build backend/CoreSuite.slnx -warnaserror           # zero-warning build
dotnet test backend/CoreSuite.slnx                         # unit + integration (Docker required)
cd frontend && npm run lint && npm run type-check && npm run test && npm run build
node scripts/e2e.mjs                                       # full stack + Playwright + telemetry check
node --test "scripts/*.test.mjs" "deploy/*.test.mjs"
```

`scripts/e2e.mjs` starts an isolated Compose project (`coresuite-e2e`) and waits for the health endpoint. It then runs Playwright, restarts the API, and checks that metrics, the startup log entry, the disk metric, the alert rules, the email contact and the dashboard reached Prometheus, Loki and Grafana. It always removes the project afterwards.

## Verified results

I ran these on my machine on 2026-12-11, on the slice 18 branch:

| Check | Result |
|---|---|
| `dotnet build -warnaserror` | 0 warnings, 0 errors |
| Backend unit tests | 882 passed, 0 failed |
| Backend integration tests | 1,081 passed, 0 failed (about 16.5 minutes) |
| `node scripts/e2e.mjs` | Passed (Playwright and the telemetry check) |
| Infrastructure script tests | 43 passed |

**Not stated here:**
- **Frontend unit test count:** not counted for this document. CI runs the suite on every push.
- **Coverage:** CI sends backend and frontend coverage to SonarCloud, but this document quotes no percentage.

## Quality gates

CI ([`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)) blocks on all of these:
- the zero-warning build;
- a stale OpenAPI document or stale generated frontend files;
- any failing test suite;
- the Playwright run and the telemetry check;
- the SonarCloud quality gate.

Locally, the same gates run once per slice, before I review it.
