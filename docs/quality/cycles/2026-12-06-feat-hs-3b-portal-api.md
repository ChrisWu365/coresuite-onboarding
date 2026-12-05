# Quality record: Slice 05 cycle 3b (`feat/hs-3b-portal-api`)

- **Date merged**: 2026-12-06
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-slice-05-...md`)
- **Scope**: backend only. Public H&S link API under `api/public/hs/{token}`: `GET` (first name, expiry, visible rows: current-version pending plus every acknowledged row, inactive documents included, with description), `GET …/acknowledgements/{id}/content` (exact version PDF, `404` for foreign / superseded rows), `POST …/acknowledgements/{id}` (employee `FOR SHARE` -> new `LockHsAcknowledgementAsync` `FOR UPDATE`, `Stateless` acknowledge, audit `HsAcknowledged` actor `employee-link`, idempotent `200`, `409 superseded`). Denial order `404` -> `403 locked` -> `403 expired`. Superseded definition extracted to `HsAcknowledgementRows.cs` (one copy); admin download body extracted to `DocumentContentReader.cs`. No migration.
- **ACs**: AC-05.11a, AC-05.12, AC-05.13, AC-05.15 (without the locked case, Slice 06), AC-05.20 (409)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. the 3a pipeline check) | 9 min 2 s (5 h 2 min, overnight wait at Gate 2) | 20,790 / 175,876 / 3,914,365 | 32 |
| Sub | `backend-dev` | Sonnet | implementation | 16 min 47 s | 117,972 | 32 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 44 s | 43,877 | 5 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| N1 | nit | `CandidatePortalSecurityTests.cs:181` | Test name `There_is_no_public_download_route` misleading now that the H&S content route exists (the route list update itself is honest) | fixed (Main Session): renamed `The_public_surface_is_exactly_the_approved_routes_and_candidates_cannot_download` |
| N2 | nit | `HsPortalReadTests.cs` | No 429 test on an H&S route (limit inherited from `PublicControllerBase`) | fixed (Main Session): `PublicRateLimitTests.H_and_s_link_lookups_over_the_limit_get_429` |

## Diff size

From `node scripts/diff-size.mjs` (working tree vs `main`, before the commit).

| Category | Files | Lines + / − |
|---|---|---|
| production | 13 | +381 / −42 |
| tests | 6 | +455 / −2 |
| generated | 2 | +696 / −0 |
| docs | 5 | +26 / −5 |

Hand-written production files: 13 (over the limit of about 10). Gate 1b sized it at "about 9" counting new files; the two extractions (`HsAcknowledgementRows.cs`, `DocumentContentReader.cs`) and their callers (`ListEmployeeHsAcknowledgements.cs`, `DownloadDocumentHandler.cs`) add four small files that keep one definition instead of copies, plus the DI and audit-constant edits.

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 5 h 2 min | 9 min 2 s | 4 h 33 min | 24 min 50 s |

Longest Main Session tool calls: all gate runs ran in the background (backend tests 3 min 30 s each run); foreground calls were each under 2 s.

Speed-ups for the next cycle: none.

## Changes to existing tests

- `CandidatePortalSecurityTests.cs`: the exact public-route list gained the three approved `api/public/hs/...` routes, and the test was renamed (N1); the candidate download probes (404 / 405) are unchanged, no assertion removed or loosened.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 420 / 535 |
| Frontend lint, type-check, tests, build | 417 |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | success (run 47537174886: backend, frontend, e2e, sonar, deploy) |

Lock tests with mutation evidence (backend-dev): `FOR UPDATE` removed from `LockHsAcknowledgementAsync` failed `Acknowledging_waits_for_the_row_lock_of_the_acknowledgement` and `Two_simultaneous_acknowledgements_leave_one_timestamp_and_one_audit_row`; `FOR SHARE` removed from `LockEmployeesForUseAsync` failed `Acknowledging_waits_for_a_change_of_the_employee`; both reverted.

## Human decisions at the gates

- Gate 1b: approved with the three recommended defaults: old 3b split into 3b (portal API), 3c (outbox admin API + Email outbox page), 3d (link UI + E2E); content of a hidden (superseded / foreign) row is `404`; portal items carry the document description.
- Gate 2: approved.
