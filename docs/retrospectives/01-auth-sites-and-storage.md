# Slice 01 retrospective: AuthN/AuthZ, Site Management & File Storage Foundation

- **Slice doc**: `docs/slices/01-auth-sites-and-storage.md` (ACs AC-01.1–01.26 as delivered; AC-01.27–01.39 belong to the later robustness work)
- **Branch(es)**: `feat/slice-01-cycle-1` (scaffolding, Compose, Caddy, CI), `feat/slice-01-cycle-2` (auth, Playwright, Sonar IDE binding), `fix/slice-01-cycle-2-sonar` (Vitest + Sonar fixes), `feat/slice-01-cycle-3` (storage, `Document`, `DocumentType`), `feat/slice-01-cycle-4` (Site CRUD + Sites UI)
- **Delivered**: 2026-12-03 (cycle 4 approved and merged; cycles 1-3 approved 2026-12-02)

Historical retrospective, written 2026-12-06 from `docs/plans/2026-12-03-slice-01-auth-sites-storage.md` (removed in Process 6; in git history at `76cb8d1`) and `docs/interaction-log/2026-12-02.md` / `2026-12-03.md` (entries 1-10). The ACs did not exist during delivery: they were reverse-engineered from code and tests and confirmed by the human on 2026-12-04.

## 1. Human Steering & Architectural Decisions

- **Phase 1 defaults accepted**: one server-rendered Razor Page `/account/login` inside `CoreSuite.Api` (over a SPA login form); CI builds `api` / `web` images, pushes to GHCR, VPS pulls; document upload/download HTTP endpoints deferred to Slice 02 (storage verified through the service only).
- **Site name unique (human adjustment at Gate 1)**: "sites name should be unique key to avoid duplication". Implemented as a hand-written case-insensitive expression index `ix_sites_name_lower` (EF cannot model it, not in the snapshot) plus a pre-check and a catch of that constraint's unique violation (`SiteRules.cs`); 409 on create and rename. Pattern reused for later unique names.
- **`Site.IsActive` is a boolean via `Activate()` / `Deactivate()`**, no Stateless machine; `Stateless` and `CsCheck` deliberately not installed in Slice 01 (YAGNI).
- **CI never installs software on the server** (human asked whether CI should install Docker "if it is industry best practice"): rejected because it would give the deploy key root; chosen a one-time `deploy/bootstrap-vps.sh` run by root plus a preflight check in the deploy job.
- **Secrets only in the server `.env`**, not GitHub secrets: the human asked if editing `.env` on the VM is best practice; kept as accepted for a single-VM Compose deploy, with GitHub Environment secrets / Key Vault named as alternatives if rotation or rebuilds become frequent.
- **Frontend coverage**: when the Sonar gate failed at 74.4% new-code coverage, the human chose Vitest unit tests over a coverage exclusion; every frontend cycle now writes colocated `*.test.ts(x)`.
- **Playwright E2E from day one** (human question, cycle 2): adopted thin (`frontend/e2e/`, CI `e2e` job that deploy waits on, gate 4 in AGENTS.md). **Local Sonar** adopted only as SonarQube for IDE connected mode: advisory, no local scanner, no pre-commit hook; CI stays authoritative.
- **Process rules the human asked to make durable in the repo, not agent memory**: plan hand-over into `.ai/current-plan.md` every cycle; branch-per-cycle then merge to `main`; archive finished plans to `docs/plans/`; interaction log per day. All added to `AGENTS.md` on 2026-12-02.
- **UI design system added by the human after plan approval** (`docs/rules/02-frontend-react.md` §3): sidebar + sticky header shell, Shadcn `DataTable` on `@tanstack/react-table`, `Sheet` (not dialog) for quick-edit forms, `lucide-react` only. Sites UI built to it.
- **Firewall exposure**: human questioned opening the VM to any source; advice recorded: port 80 must stay open to `Any` for Let's Encrypt HTTP-01, 443 may be restricted to the human's IP while single-user.
- **Ambiguous approval handled conservatively**: an "Approved" while the backend sub-agent was still running was treated as design approval, not Human Gate 2 (log 2026-12-02 #10).

## 2. Code Auditor Findings

No severity-tagged table was kept for Slice 01; only the items below were recorded, with severity where the source gave one ("not recorded" otherwise).

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| not recorded | `CoreSuite.Api` startup (cycle 1) | Build-time OpenAPI export boots the app, so migrations / seeding must be skipped and need no DB | fixed in cycle 2 (`AuthSetup.IsOpenApiBuild`) |
| not recorded | API behind Caddy TLS (cycle 1) | Forwarded headers needed so the OpenIddict issuer uses `https://<DOMAIN>` | fixed in cycle 2 |
| not recorded | `LocalFileStorageService` (cycle 3) | Failed / cancelled upload left an orphan partial file | fixed |
| not recorded | storage tests (cycle 3) | Test-only setter on production code | fixed |
| SonarCloud gate | `.github/workflows/ci-cd.yml`, `Program.cs` | Unpinned third-party actions, `npm ci` without `--ignore-scripts`, `app.Run()` not awaited, `npx` in CI | fixed (became Sonar conventions) |
| nit | `/connect/logout` | `GET` without `id_token_hint` still clears the session | accepted (recorded as accepted nit; pre-dates the "only the human may accept" rule) |
| nit | auth tests | No test triggers lockout | deferred → robustness (GAP-01.4) |
| nit | SharedKernel | References `Npgsql.EntityFrameworkCore.PostgreSQL` only for EF types (plain EF Core not approved) | accepted (audit nit) |
| nit | storage root | Root of `/` or `C:\` rejects every key (fail-closed); symlinks not resolved | accepted (audit nit) |
| nit | `SitesController.ToActionResult` | Maps any non-NotFound failure to 409 (N4) | deferred: revisit when a third error kind appears (it did in Slice 02) |
| nit | OpenAPI / Sites UI (N1-N7) | `address` marked required though optional; no `null`-body test; first-segment-only camel-casing; DB-collation order; lingering error banner | accepted (audit nits, cycle 4; verdict PASS WITH NITS, no must-fix) |

## 3. Drift & Tech Debt Watch

- **Accepted-nit habit**: Slice 01 filed several known weaknesses as "accepted nits". The human later (2026-12-03) added AGENTS.md §3 rule 4 "Simple, Never Quick-and-Dirty", so this pattern is no longer allowed without explicit human acceptance.
- **Last-write-wins on `Site`** (GAP-01.1), deactivation with active assignments (GAP-01.2), untested lockout / `invalid_grant` (GAP-01.4), no token revocation on sign-out (GAP-01.5), unmapped missing/corrupt file (GAP-01.7), no storage-level size cap (GAP-01.8), forwarded headers trust any proxy (GAP-01.14): scheduled into the robustness work, see `00-platform-hardening.md` (AC-01.27+).
- **Low gaps, deferred (neither scheduled nor accepted)**: untrimmed-length validation (GAP-01.3); no password reset / MFA (GAP-01.6); orphan encrypted file on crash between upload and commit (GAP-01.9, revisit if a cleanup job appears); no audit log of auth / site changes (GAP-01.10); no paging on Sites (GAP-01.11, revisit when site count grows); duplicate-name 409 not covered end to end (GAP-01.12); refresh-token expiry / cross-tab sign-out without E2E (GAP-01.13).
- **Forwarded headers trust proto + host from any proxy**: safe only while the `api` service publishes no port. Trigger: any Compose change that exposes the API.
- **Local environment**: Windows reserves TCP 5041-5140 / 5153-5252, so API 5080 and Vite 5173 cannot bind; verification goes through the Compose stack at `https://localhost`.
- **`@tanstack/react-table` is v9** (`useTable`), not the v8 API in shadcn docs; shadcn CLI tries to add the unapproved `@fontsource-variable/geist`.

## 4. Time & Token Usage

Historical: aggregated from `docs/plans/2026-12-03-slice-01-auth-sites-storage.md` (removed in Process 6; in git history at `76cb8d1`) and `docs/plans/2026-12-03-slice-02-candidate-flow.md` (removed in Process 6; in git history at `76cb8d1`) ("Cycle 1 and Slice 01 were not recorded (figures no longer available)"). Usage tracking started in Slice 02 cycle 2.

| Cycle / branch | Main tokens | Sub-agent tokens | Elapsed / wall | Prod files / lines |
|---|---|---|---|---|
| `feat/slice-01-cycle-1` | not recorded | not recorded | not recorded | not recorded |
| `feat/slice-01-cycle-2` (+ `fix/slice-01-cycle-2-sonar`) | not recorded | not recorded | not recorded | not recorded |
| `feat/slice-01-cycle-3` | not recorded | not recorded | not recorded | not recorded |
| `feat/slice-01-cycle-4` | not recorded | not recorded | not recorded | not recorded |
| **Total** | not recorded | not recorded | not recorded | not recorded |

Test counts recorded: after cycle 3: 32 unit, 27 integration, 31 Vitest. After cycle 4: 49 unit, 46 integration, 56 Vitest (frontend coverage 100% lines, 98.3% branches), Playwright 4/4.

## 5. Diff Footprint

Historical: diff size was not recorded for Slice 01 (`scripts/diff-size.mjs` did not exist yet). Merge commits: `05c92f4` (cycle 2), `069dae4` (Sonar fix), `1e37735` (cycle 3), `43d1219` (cycle 4); cycle 1 merge not named in the sources.

| Branch | Prod files | Lines |
|---|---|---|
| all Slice 01 branches | not recorded | not recorded |
