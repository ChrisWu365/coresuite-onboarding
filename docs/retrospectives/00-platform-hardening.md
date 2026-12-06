# Slice 00 retrospective: platform hardening, quality gates and process

- **Slice doc**: none (cross-cutting work). ACs: robustness AC-01.27–01.39, AC-02.35–02.39, AC-03.30–03.33 (in the slice docs); tooling AC-G.1–G.6 (`docs/plans/2026-12-04-gates.md` (removed in Process 6; in git history at `76cb8d1`)), AC-A.1–A.9 (`docs/plans/2026-12-04-architecture.md` (removed in Process 6; in git history at `76cb8d1`)), AC-D.1–D.9 (`docs/plans/2026-12-05-docs.md` (removed in Process 6; in git history at `76cb8d1`)); process cycles have none
- **Branch(es)**: `feat/robustness-1`, `feat/robustness-2`, `feat/robustness-3`, `feat/robustness-3b`, `feat/robustness-4-security`, `feat/ui-favicon`, `feat/gates-1-eol`, `feat/gates-2-analyzers`, `fix/gates-2-docker-editorconfig`, `feat/gates-3-style`, `feat/architecture-1-archunit`, `feat/docs-1-rules`, `feat/quality-1-metrics`, `feat/process-1-factory`, `feat/process-2-scripts`, `feat/process-2-sonarfix`
- **Delivered**: 2026-12-04 (robustness, gates, architecture) to 2026-12-05 (docs, quality, process)

Historical retrospective, written 2026-12-06. Driver: `docs/retrospectives/00-architecture-assessment.md` (human: "APPROVED all your recommendations"), roadmap robustness → gates → architecture → docs, all before Slice 04.

## 1. Human Steering & Architectural Decisions

**Robustness** (`docs/plans/2026-12-04-robustness.md` (removed in Process 6; in git history at `76cb8d1`))
- **Typed errors over string matching**: `Error(Kind, Code, Message, Field?)` + one `ResultControllerBase` mapping replaced four `ToActionResult` copies; `DomainExceptionHandler` maps stray `DomainException` to 409. No controller-level mapping allowed since.
- **Site deactivation with active assignments**: the human chose "ask for confirmation ... all assignments will be ended along with this action" → 409 + `activeAssignmentCount` unless `endActiveAssignments: true`; server decides, not a client pre-count (race-safe).
- **Blind index over decrypt-and-compare** (human correction at cycle 3 Gate 2): "decrypt every employee and every open candidate on each create or convert, that is a typical fast-but-bad solution". The human then asked whether blind indexing was rejected as "too complex"; it had been overlooked, not rejected. Chosen: HMAC-SHA256 fingerprint under an HKDF subkey, unique partial index on employees, fail-loud startup backfill naming employee ids (never emails), column nullable. Also new AC-03.33: employee email edits stay unique.
- **Security defaults** (Gate 1): built-in `Microsoft.AspNetCore.RateLimiting` (no package), 30 lookups / 10 uploads per IP per minute; sign-out revokes refresh tokens; access tokens 1 h → 15 min; forwarded headers trusted only from the container network.
- **VPS client-IP check as a plan open item, not a scheduled task**; the human ran it (no AAAA record, phone test passed) and flagged shared IPv6 limits as "an issue"; resolved as a recorded IPv6 guard, not a code change, since no AAAA record exists.
- "Candidate not found." confirmed for the 404 detail page.

**Gates / architecture / docs**
- **Measure first, ratchet don't sweep**: analyzers measured (439 CA1707 in tests, ~40 others) before enabling. Approved exceptions only: CA1707 off in tests, CA1716 off repo-wide, `GenerateDocumentationFile` with CS1591 off, migrations `generated_code`. Everything else fixed, incl. a real 404 defect in `DocumentsController.Download`.
- **Favicon on its own branch** (`feat/ui-favicon`), kept out of the tooling diff.
- **ArchUnitNET approved** (`TngTech.ArchUnitNET.xUnit` 0.13.5, test project only); five rules, both existing violations fixed, no baseline; rule 4 also bars area-shared code from using a slice handler; Identity excluded from rule 5 with a reason.
- **Docs cycle**: conventions promoted from plan notes into `docs/rules/01`-`05`; environment facts stay in the plan; "ratchet, don't sweep" is `03-verification.md` §7; `05-golden-sample.md` mandatory before a new slice (AGENTS.md §2, step 7a).

**Process interventions (interaction logs 2026-12-04 / 2026-12-05)**
- **Quality records per cycle** (`docs/quality/`), replacing scattered usage logs; resolutions limited to fixed / deferred / accepted by the human / not a defect.
- **Pipeline**: watch in the background, `gh run list` check as the first step of each cycle; later `scripts/watch-run.mjs` after a `gh run watch` exited early with its output discarded.
- **Branch names** `feat/<slice>-<cycle>-<keyword>`; **cycle size** reworded to about 10 hand-written production files sized at Gate 1 (every robustness cycle had 15-30).
- **Standing permission**: "you can always stop it to run e2e" (local stack stop / restart without asking).
- **Usage and diff metrics**: the human asked why Main Session tokens were missing → `scripts/session-usage.mjs`; then lines / files and time per tool → `scripts/diff-size.mjs`, time split and speed-up proposals ("which do not lower code quality").
- **Gate-run rules** (quality 1 Gate 2): re-run a harness-stopped gate without asking; the Main Session re-run may skip the side the diff does not touch.
- **Rules in files, not memory**: "save it in files instead of your memory ... works with the code in different machines" → `/clear` wording in AGENTS.md §7 step 8, E2E permission in §5; then "like a software factory, where I can still work as human gates" → kick-off step 0, Gate 1a / 1b, fresh-machine bootstrap, versioned `.claude/settings.json` allowlist, repo-local `dotnet-ef`.
- **Allowlist tightened by the human's approval** (agents may not edit permission settings): only `dotnet ef migrations`, exact `git push origin main`, deny `dotnet ef database` and `docker volume rm`; the human added the two script allow rules.
- **Generated-files red line** (AGENTS.md §6): never read `openapi.json` / `schema.d.ts` whole or review their diffs; auditor diff excludes them.
- **Accepted Sonar findings** (human reviewed as Safe, local tooling): S4036 at `scripts/diff-size.mjs:33`, `scripts/e2e.mjs:50`, `:84`, `scripts/watch-run.mjs:28`. S8705 at `scripts/watch-run.mjs:24` was fixed, not accepted.
- **SonarCloud permissions**: the human found lost project permissions behind the gates 2 `sonar` 500s and re-granted them.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `backend/tests/CoreSuite.UnitTests/ArchitectureTests.cs:135-137` | Rule 4 exempted the whole bare module namespace (loophole for the leak AC-A.4 forbids) | fixed (narrowed to `DependencyInjection`, probe proved it) |
| should-fix | `Features/Employees/EndAssignment/EndAssignment.cs` | Unlocked assignment read raced site deactivation (double end, second audit row) | fixed (`LockAssignmentAsync` + 2 concurrency tests) |
| nit | `PersonEmails.cs` | O(N) decrypt-every-row duplicate check | fixed in robustness 3b (human rejected the "acceptable trade-off" framing) |
| nit | `Features/Employees/UpdateEmployee/UpdateEmployee.cs` | Employee email could change to one in use | fixed in 3b (AC-03.33) |
| should-fix | `SharedKernel/AesGcmFieldProtector.cs` (`Fingerprint`) | Length prefix in machine byte order | fixed (little-endian) |
| nit | `AesGcmFieldProtector.cs` | Key rotation would invalidate all fingerprints; backfill fills NULLs only | deferred → cycle introducing key rotation (§3) |
| should-fix | `CoreSuite.Api/Auth/ConnectController.cs` (`Logout`) | Logout CSRF: cookie alone revoked all tokens | fixed (revoke only on a validated `id_token_hint`; tampered-hint test) |
| nit | `SharedKernel/PublicRateLimiting.cs` | No upper bound on config override (could disable the limit) | fixed (1-100000, fails startup) |
| nit | `SharedKernel/LocalFileStorageService.cs` | Directory created before the capped read | fixed |
| should-fix ×3 | robustness 2 frontend | Not itemised at the time | fixed |
| should-fix (recorded as minor) | `docs/rules/01-backend-dotnet.md:8` | `ActionResult<T>` rule impossible for file downloads | deferred → docs cycle (fixed there) |
| should-fix | `docs/rules/01-backend-dotnet.md` §4 | Rule "catch `DomainException` only with a field" contradicted `AssignSite.cs` / `EndAssignment.cs` | fixed (rule reworded to match code) |
| should-fix | `docs/rules/03-verification.md` §4 | Environment fact and unsourced process rule in a rule file | fixed |
| should-fix | `scripts/diff-size.mjs` | Default `main...HEAD` missed the uncommitted cycle | fixed (working tree + untracked) |
| nit | `scripts/session-usage.mjs` | Labels fell back to raw command text (could leak secrets into records) | fixed |
| should-fix | `.claude/settings.json` | `dotnet ef:*` allowed `database drop`; push prefixes let `--force` / `+ref` through | fixed (human-approved edit) |
| should-fix | AGENTS.md §4 | Kick-off merged AC confirmation into Gate 1; fresh-machine setup undocumented | fixed (Gate 1a / 1b, bootstrap list) |
| should-fix | `scripts/e2e.mjs` | Hand-rolled `.env` parser differs from Compose | fixed (`docker compose config --format json`) |
| nit | `scripts/e2e.mjs` | Password could appear in Playwright logs / traces | not a defect (never printed; reports gitignored; CI uses throwaway credentials) |
| — (SonarCloud in CI, missed by the audit) | `scripts/watch-run.mjs:24` | Sonar S8705: raw run id reached `execFileSync` | fixed on `feat/process-2-sonarfix` |

## 3. Drift & Tech Debt Watch

- **Data key rotation** must recompute every `*_fingerprint` column (backfill fills only NULLs). Trigger: introducing key rotation.
- **IPv6 guard**: if an AAAA record is ever added, enable IPv6 on the compose network first, or all IPv6 visitors share one rate-limit budget.
- **`OpenApiLineEndings.cs`** normalizes only schema / operation descriptions. Trigger: a multi-line `<param>` / response doc fails the CI drift check.
- **New `backend/` root build-config files** must be copied into the api image (`fix/gates-2-docker-editorconfig` broke CI once).
- **Sonar runs only in CI**: audit and local gates missed S8705 / S4036; Gate 2 summaries must name new hotspots (`03-verification.md` §5).
- **`Employee.LifecycleStatus` had no `Stateless` machine** although `04-domain-rules.md` requires it → Slice 06.
- **SonarCloud PR analysis** still fails until the project is rebound to this repository.
- **Never run `dotnet format style --diagnostics IDE0005`** here (rewrote 159 files, broke the build).
- **Expected refusals are not logged**: .NET 10 does not log exceptions handled by an `IExceptionHandler` (by design, robustness 1).

## 4. Time & Token Usage

Historical: aggregated from `docs/quality/README.md` index rows and `docs/quality/cycles/2026-12-0[45]-*.md`. "Wall" = Main Session wall time (active / waiting on human / background).

| Cycle | Branch | Sub-agent tokens | Main active / wall | Prod files (lines + / −) |
|---|---|---|---|---|
| Robustness 1 | `feat/robustness-1` | 169,114 | 14 min 55 s / 1 h 29 min | 30 (+207 / −205) |
| Robustness 2 | `feat/robustness-2` | 160,831 | 20 min 46 s / 1 h 15 min | 24 (+148 / −80) |
| Robustness 3 | `feat/robustness-3` | 418,836 | 35 min 23 s / 2 h 27 min (shared with 3b) | 26 (+527 / −43) |
| Robustness 3b | `feat/robustness-3b` | 169,222 | shared with 3 | 15 (+272 / −43) |
| Robustness 4 | `feat/robustness-4-security` | 239,066 | 13 min 4 s / 1 h 47 min | 20 (+338 / −28) |
| Gates 1 + favicon | `feat/gates-1-eol`, `feat/ui-favicon` | 23,169 | 18 min 27 s / 1 h 3 min | 5 (+27 / −1) |
| Gates 2 | `feat/gates-2-analyzers` (+ `fix/gates-2-docker-editorconfig`) | 97,283 | 10 min 25 s / 1 h 31 min | 12 (+54 / −29) |
| Gates 3 | `feat/gates-3-style` | 89,531 | 5 min 5 s / 36 min 4 s | 9 (+67 / −6) |
| Architecture 1 | `feat/architecture-1-archunit` | 99,071 | 12 min 34 s / 1 h 3 min | 5 (+36 / −24) |
| Docs 1 | `feat/docs-1-rules` | 76,577 | shared with Quality 1 | 0 (+0 / −0) |
| Quality 1 | `feat/quality-1-metrics` | 46,374 | 20 min 11 s / about 52 min (incl. Docs 1) | 2 (+162 / −5) |
| Process 1 | `feat/process-1-factory` | 28,856 | 17 min 46 s / 1 h 23 min (whole session incl. Slice 04 cycle 2) | 2 (+61 / −1) |
| Process 2 | `feat/process-2-scripts` (+ `feat/process-2-sonarfix`) | 26,094 | 6 min 6 s / 6 min 43 s (to Gate 2) | 2 (+166 / −0, before audit fixes) |
| **Total** | 13 cycles | **1,644,024** | not summed (shared sessions overlap other work) | **152 (+2,065 / −465)** |

Sub-agents ran on Sonnet; Process 2 was implemented by the Main Session (only the auditor was a sub-agent).

## 5. Diff Footprint

Historical: per-cycle figures from `scripts/diff-size.mjs`, backfilled from merge commits for cycles before 2026-12-05 (see the "Prod files" column above; totals exclude the human's `.claude/settings.json` +2 in Process 2 and the sonar-fix branch). Robustness 1-4 exceeded the ~10 production-file limit (introduced at the end of robustness 4); Gates 2 was sized as one tooling change plus one follow-up file. Test counts: backend 289 / 330 → 344 unit / 391 integration; frontend 298 → 327.
