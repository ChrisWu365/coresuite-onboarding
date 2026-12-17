# Slice 30 retrospective: Tenant isolation in the database

- **Slice doc**: `docs/slices/30-database-tenant-isolation.md` (ACs AC-30.1-30.18)
- **Branch(es)**: `feat/30-database-tenant-isolation`
- **Delivered**: 2026-12-17 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Migrations stay inside the api container**: chosen over a separate migration step, which is the established practice and would keep the owner password out of the running application. The slice guards against a forgotten tenant condition, and whoever takes over that container already holds the data encryption key (recommended, named as a workaround)
- **A second database login with its own required secret**, `POSTGRES_APP_PASSWORD`: row-level security never applies to a superuser (recommended)
- **A redeploy can change the new password**, unlike `POSTGRES_PASSWORD` (recommended)
- **An unsafe role stops the start in every environment**, not only in Production, so tests and local runs cannot hide a wrong set-up (recommended)
- **Deviation from the approved design**: the advisory lock around the role set-up was removed again after the audit. Production runs one api container, so two starts never meet.

## 2. Code Auditor Findings

Two audit rounds, no must-fix, no way around the isolation found.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `ScramSha256.cs` | A password that Unicode normalisation changes (full-width letters, superscripts) could never log in | fixed: normalised as Npgsql does, with a real login test |
| should-fix | `DatabaseRoleSetup.cs` | Untested retry loop and lock for concurrent starts that do not happen | fixed: both removed |
| should-fix | `restore.sh`, `DatabaseRoleSetup.cs` | After a restore everyone could run the portal link function again | fixed: revoked at every start |
| should-fix | `backup.test.mjs`, `restore.test.mjs` | AC-30.15 and 30.16 were only checked as text | fixed: a real dump of two tenants restored into a new server |
| nit | `DatabaseRoleSetup.cs` | The safety check missed members of other superusers and schema owners | fixed |
| nit | `DashboardKit.cs`, comments, README, refusal message | Handler under test ran as the owner; incomplete texts | fixed |
| gate 2 (Main Session) | `ApiFactory.cs` | The new test hosts passed EF's limit of 20 service providers per process; one test failed in the full suite only | fixed at the cause: the hosts of a factory share one encryption interceptor |

## 3. Drift & Tech Debt Watch

- **The api container holds the owner password** for its whole life, although only start-up uses it. Trigger: a second api instance, an external security review, or a move of migrations out of the api.
- **Row-level security does not stop injected SQL**, which could set `app.tenant_id` itself. Trigger: any SQL that is not parameterised.
- **The `identity` schema has no row-level security** (out of scope): membership is read before a tenant is known. Trigger: slices 33 and 34, which add screens over members and tenants.
- **One extra round trip per opened connection** sets the tenant; not measured. Trigger: a latency alert, or a handler that opens many connections.
- **Two simultaneous first starts** can fail in the role set-up; the container then restarts. Trigger: a second api instance.
- **Before deploying**: add the GitHub secret `POSTGRES_APP_PASSWORD`; the open steps of slices 36 and 39 come first.

## 4. Time & Token Usage

- **Agent time**: 1:29 up to Human Gate 2 = the Main Session's active time + waiting on background work.

```text
Session 8b3e262d-e2c8-4219-b581-a18b201ffa66  2026-12-17 02:06Z → 2026-12-17 04:09Z (wall 2 h 3 min)
  First prompt: <ide_opened_file>The user opened the file d:\1_Projects\github\human-resource-management\README.md i
  Branches: main, feat/30-database-tenant-isolation
  Models: claude-opus-5-5
  Active 11 min 7 s | 37 requests | 48 tool calls | output 43,143 | fresh input 214,875 | cache read 6,403,212
  Wall split: active 11 min 7 s | waiting on the human 33 min 24 s | waiting on background work 1 h 18 min
  Time per tool: Bash 42× 5 min 28 s | Agent 3× 0 min 5 s | SendMessage 1× 0 min 0 s | ToolSearch 1× 0 min 0 s
      1 min 31 s  Bash: Add the new secret to Compose, workflows, scripts and docs, then run the script tests
      1 min 24 s  Bash: Add a backup test and check the scripts
      0 min 16 s  Bash: Record the approved design and read the scripts' tests
      0 min 16 s  Bash: Confirm the criteria and inspect background work, scan rules and raw SQL
      0 min 16 s  Bash: Try row-level security, the restricted role and restore in a throwaway PostgreSQL containe
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | agent default | implementation | 38:41 | 293,736 | 86 |
| `code-auditor` | Sonnet | audit | 7:20 | 170,829 | 33 |
| `backend-dev` | agent default | audit fixes | 12:48 | 94,000 | 27 |
| `code-auditor` | Sonnet | second round | 1:38 | 192,998 | 4 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +1897 / −0 |
| tests | 37 | +1236 / −73 |
| docs | 8 | +109 / −13 |
| production | 19 | +376 / −26 |

Hand-written production files: 19 (+376 / −26)
```
