# Slice 34 retrospective: Platform administration

- **Slice doc**: `docs/slices/34-platform-administration.md` (ACs AC-34.1–34.16, 34.23, 34.25–34.27; 34.17–34.22 and 34.24 are in slice 42)
- **Branch(es)**: `feat/34-platform-administration`; before it `fix/33-openapi-order` (main's CI after slice 33)
- **Delivered**: 2026-12-22 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Gate 1a, five defaults taken**: only `ADMIN_EMAIL` is platform administrator, stored on the account with no screen; reactivating always makes a tenant `Active`; a reason only for suspending, an optional note otherwise; no per-employee count in the list; the expiry date is the last day with access in NZ time, a date before today refused (recommended). Four ACs were added at the gate: AC-34.25 (platform pages without a usable company), AC-34.26 (the first owner's invitation: resend, revoke, `owner_exists`), AC-34.27 (rename rules), and the allowed status moves written into AC-34.11.
- **Create in one transaction across Identity and Hr**: chosen over a "set-up complete" flag, which would need resume logic and a second condition in the access rule. `ITenantSetup` (SharedKernel, implemented in Hr) joins Identity's transaction and sets `app.tenant_id` with `set_config(..., true)` (recommended).
- **`Tenant.IsOpenOn` callers**: AGENTS.md §3 now names invitation acceptance, which slice 33 had added without updating the rule. The platform list gets `hasAccess` from the tenant directory, so the browser does not repeat the rule (recommended).
- **Own shell for `/platform`** outside the company gate, so an administrator without a usable company can still open the pages (recommended).
- **SonarCloud**: the `sonar` job failed three times on main because the private-project line limit was exceeded. The human made the SonarCloud project public; the re-run was green.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `Identity/Platform/PlatformErrors.cs` | `NameRequired`, `StartStatus`, `ReasonRequired` unused (the validators write those messages) | fixed: removed |
| should-fix | lock tests | mutation evidence not yet recorded | fixed: `backend-dev` removed `FOR UPDATE` from `PlatformLocks.LockForChangeAsync` and the tenant lock from `InviteOwner` / `PlatformOwnerInvitations.LockOpenAsync`. 7 of 10 lock tests then failed ("The request did not wait for the lock on the company row", "Collections differ"); the 3 stale-version tests do not depend on the lock |
| should-fix | `.ai/current-plan.md` | design said `features/platform/`, code is in `features/hr/platform/` (lint boundaries allow only a module's own `shared/`) | fixed: plan wording |
| nit | `IdentitySeeder.GrantPlatformRightOnceAsync` | the audit row is the only memory of an earlier grant | fixed: comment |
| nit | `PlatformData.RecordPlatform` | a note over 500 characters is cut | not a defect: reason and note are validated to 500, the rename note is at most about 403 |
| nit | `CreateTenantHandler` | `ILike` pre-check and `lower(name)` index can differ for exotic Unicode | not a defect: the 23505 mapping gives the same field error |

Main's CI after slice 33 (`fix/33-openapi-order`, own audit, no findings to fix): `openapi.json` listed paths and tags in controller discovery order, which differs between Windows and Linux. `OpenApiStableOrder` sorts them; schemas are already sorted by the writer.

## 3. Drift & Tech Debt Watch

- **Test clients renew their sign-in**: `RenewingBearerHandler` (integration tests) signs in again once a kit client's token is older than 10 minutes, after the shared `TenantScenario` client outlived the 15-minute token when the local suite grew to about 19-20 minutes. Kit clients are now made with `CreateDefaultClient`, without the cookie handler and redirects of `CreateClient()`; the full suite passed. Revisit if a test needs cookies or redirects through `CreateApiClientAsync`. Inferred, not seen: renewing with the refresh token failed (400), probably because another test's sign-out of the seeded admin revokes all of that user's tokens.
- **Name uniqueness**: tests that create tenants must use unique names (`ux_tenants_name_lower`); five test files were changed. A database holding two tenants whose names differ only in case cannot take the migration (open item before the deploy).
- **Local suite length**: integration tests about 19-20 minutes locally (1634 tests). CI runs collections as separate jobs.
- **The platform right has no screen**: removing it is a database change. Slice 42 and later decide whether more administrators are needed.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 4:09 = active 0:56 + waiting on background work 3:13 (one Main Session so far; it also holds the `fix/33-openapi-order` work).

```text
Session dcd2b80a-9150-493d-8390-6b63ff56dade  2026-12-21 23:10Z → 2026-12-22 04:13Z (wall 5 h 2 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, fix/33-openapi-order, feat/34-platform-administration
  Models: claude-opus-5-5
  Active 55 min 45 s | 117 requests | 99 tool calls | output 66,585 | fresh input 206,079 | cache read 17,959,251
  Wall split: active 55 min 45 s | waiting on the human 53 min 57 s | waiting on background work 3 h 13 min
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `Explore` | Sonnet | Phase 1 code map | 2:32 | 87,210 | 23 |
| `general-purpose` | Sonnet | Gate 1b prototype | 4:48 | 122,764 | 15 |
| `backend-dev` | Sonnet | contract freeze | 4:57 | 111,362 | 41 |
| `backend-dev` | Sonnet | implementation (resumed; harness figures) | 28:09 | 321,373 | 119 |
| `frontend-dev` | Sonnet | implementation | 26:14 | 226,927 | 82 |
| `code-auditor` | Sonnet | audit | 2:09 | 94,295 | 12 |
| `backend-dev` | Sonnet | tenant name collisions (fresh) | 2:21 | 33,031 | 4 |
| `backend-dev` | Sonnet | expired test token (fresh) | 45:16 | 85,807 | 52 |

Fix branch on `main` (not counted below): one `code-auditor` run (23,205 tokens) and `git-committer` (24,182 for its three turns).

### Improvement

- **Rework share**: 11% = 118,838 tokens after the first pass (the two gate 2 fix runs) / 1,082,769 sub-agent tokens of the slice. The audit fixes were made in the Main Session.
- **Largest avoidable cost**: one full 20-minute collection run was wasted. I piped gate 2 into `grep` for the summary lines only, so the failure's message and stack were dropped twice, and the collection had to be run again with the output kept in a file. In all, gate 2 ran four times (about 78 minutes), plus the 45-minute investigation run.
- **Result of the last change**: gate 2 with `--blame-hang-timeout 5m --blame-hang-dump-type none`: keep. Four full gate 2 runs and three collection runs all ended with output, and none sat silent beyond the timeout. No must-fix findings, and no CI failure on the slice branch yet.
- **One change for the next slice**: the full output of gates 2 and 4 goes to a file in the scratchpad, and the summary and every failure with its message are read from that file, never only from a filtered pipe. AGENTS.md §5, gate-run rules. It adds a step and removes nothing. Approved by the human at Gate 2 and made in AGENTS.md §5.

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 6 | +3398 / −1 |
| tests | 33 | +3444 / −20 |
| docs | 9 | +405 / −14 |
| production | 62 | +2059 / −62 |

Hand-written production files: 62 (+2059 / −62)
```
