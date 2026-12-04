# Quality record: Robustness cycle 4 (`feat/robustness-4-security`)

- **Date merged**: 2026-12-04
- **Plan**: robustness plan, archived as `docs/plans/2026-12-04-robustness.md` (cycle 4, the plan's last)
- **Scope**: lockout / `invalid_grant` tests, sign-out token revocation and 15-minute access tokens, defined responses for missing / corrupt stored files, 10 MB cap inside the storage service, per-IP rate limiting on public endpoints with the portal's 429 message, forwarded headers trusted only from the container network.
- **ACs**: AC-01.35, 01.36, 01.37, 01.38, 01.39, 02.38

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. E2E twice, records, process change) | 10 min 45 s active (wall about 1 h 25 min) | output 21,760 / fresh input 75,960 / cache read 2,618,333 | 26 |
| Sub | `backend-dev` | Sonnet | implementation | 22 min 29 s | 116,486 | 56 |
| Sub | `frontend-dev` | Sonnet | types + portal 429 message | 4 min 30 s | 38,105 | 14 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 7 s | 45,110 | 4 |
| Sub | `backend-dev` (fresh) | Sonnet | audit fixes F1-F4 | 6 min 22 s | 39,365 | 23 |

Main Session figures are taken before the commit and merge.

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `CoreSuite.Api/Auth/ConnectController.cs` (`Logout`) | GET `/connect/logout` revoked all of a user's tokens on the login cookie alone, so any cross-site navigation could kill them (logout CSRF). | fixed by `backend-dev`: revocation only for the subject of an `id_token_hint` that OpenIddict validated; the cookie alone signs out without revoking; test `Sign_out_by_the_login_cookie_alone_revokes_nothing` |
| F2 | nit | `IntegrationTests/SignOutTests.cs` | No negative test that a forged or tampered hint revokes nothing. | fixed by `backend-dev`: `A_tampered_id_token_hint_revokes_nothing_and_is_not_a_server_error` (garbage and altered token → 302, victim's refresh still 200) |
| F3 | nit | `SharedKernel/LocalFileStorageService.cs` | Directory created before the capped read, so a refused upload could leave an empty folder. | fixed by `backend-dev`: directory created after the read; AC-01.38 test asserts nothing is created |
| F4 | nit | `SharedKernel/PublicRateLimiting.cs` (`Limit`) | No upper bound on the config override, so a huge value silently disabled the limit. | fixed by `backend-dev`: values outside 1-100000 fail startup naming the key (theory test) |

## Diff size

From `node scripts/diff-size.mjs` on `8807a14^1..8807a14` (backfilled 2026-12-05).

| Category | Files | Lines + / − |
|---|---|---|
| production | 20 | +338 / −28 |
| tests | 16 | +697 / −2 |
| generated | 2 | +93 / −0 |
| docs | 7 | +206 / −83 |

Hand-written production files: 20 (over the limit of about 10; the limit was introduced at the end of this cycle, after it was sized).

## Time

From `node scripts/session-usage.mjs 4a535fc1` (backfilled 2026-12-05).

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 47 min | 13 min 4 s | 54 min 47 s | 39 min 24 s |

Longest Main Session tool calls:
- 3 min 7 s: Bash: Frontend lint, type-check, test, build
- 1 min 59 s: Bash: Backend build and test gates
- 1 min 19 s: Bash: Run E2E on isolated stack, then restore human stack

Speed-ups for the next cycle: not assessed (backfilled).

## Changes to existing tests

- `AdminAuthorizationTests.Admin_signs_in_with_pkce_and_reads_own_profile`: `expires_in` range 3590-3600 → 890-900, as AC-01.36 sets the access token lifetime to 15 minutes; the range is as tight as before.
- `LocalFileStorageServiceTests` (two "no partial file" tests): the constructor now creates the storage root, which the upload used to create as a side effect before F3; assertions unchanged.
- `DocumentDownloadTests.A_document_whose_file_is_missing_from_storage_returns_404`: AC-01.37 trait added; unchanged otherwise.
- `ApiFactory`: rate limits set to 100000 for the shared host and `ClientAddressFilter` registered.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 339 unit / 391 integration |
| Frontend lint, type-check, tests, build | 327 tests, build green |
| Browser E2E | 8/8 (run before and after the F1 fix) |
| Pipeline on `main` | success (run 47274896104; sonar, backend, frontend, e2e, deploy) |

## Human decisions at the gates

- Human Gate 1 (plan, 2026-12-04): built-in rate limiting per client IP, 30 lookups / 10 uploads per minute; sign-out revokes refresh tokens; access tokens 15 min; forwarded headers trusted only from the Docker network.
- Human Gate 2 (2026-12-04): APPROVED. The VPS client-IP check is an open item in the plan after the deploy, not a scheduled task. The review-cycle size rule was reworded to about 10 hand-written production files, sized at Gate 1 (AGENTS.md §4 Phase 3, §7 step 2).
