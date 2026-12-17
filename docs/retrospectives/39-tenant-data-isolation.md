# Slice 39 retrospective: Tenant data isolation

- **Slice doc**: `docs/slices/39-tenant-data-isolation.md` (ACs AC-29.1-29.4, 29.6, 29.15-29.25, 29.28, 29.35, 29.36, 29.39, 29.40, AC-39.1, 39.2)
- **Branch(es)**: `feat/39-tenant-data-isolation`
- **Delivered**: 2026-12-17 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **The email worker gets its tenants from the Identity module** (`ITenantDirectory`) and reads one tenant's queue at a time, instead of one query for the tenants with due jobs. That query would have crossed tenants, which AC-29.21 does not allow and slice 30 would block. Cost: one small query per tenant every 5 seconds (recommended)
- **Prototype for screens**: the human asked for design prototypes as in the redesign slices. New rule in `AGENTS.md` §4: a slice with new or changed screens presents one at Gate 1b. First used by slice 37 (recommended)
- The rest of the design was approved at the Gate 1b of slice 29 and held without change: 18 tables, 29 foreign keys, 4 unique indexes per tenant.

## 2. Code Auditor Findings

Three audit rounds. No cross-tenant leak and no migration defect was found in the production code; almost everything was about tests that would have passed with the isolation broken.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `TenantSourceRules.cs` | The raw SQL scan skipped statements it could not read and accepted several unscoped forms (`SET`, `DO UPDATE`, comma join, `OR`, advisory key) | fixed: unreadable calls fail, each form is a test row |
| must-fix | `TenantIsolationWriteTests.cs` | Naming another tenant's contract template was not tested (AC-29.17) | fixed in the second run; the first run reported it as done although it was not in the file |
| must-fix | `TenantIsolationReadTests.cs` | 404 was not asserted (AC-29.16), and the dashboard check looked for a value the feed never holds (AC-29.15) | fixed |
| must-fix | `TenantLockTests.cs` | "Assign to all" and the link emails were missing, and a refused request counted as a pass (AC-29.20) | fixed |
| must-fix | `TenantPortalTests.cs`, `TenantMigrationDataTests.cs` | Rows written through a link (AC-29.24) and old links to the end of the journey (AC-29.22) were not tested | fixed: both run over HTTP |
| must-fix | `TenantPortalContentTests.cs` | A new test depended on the order of the tests | fixed: its own template |
| should-fix | several `Tenant*` tests | AC-29.19, 29.23, 29.39 and the email list were only partly proven; switching tenant was not restricted by a test | fixed |
| should-fix (Main Session, before the audit) | `TenantMigrationDataTests.cs` | AC-29.4 names a signed agreement PDF; only an ordinary file was tested | fixed |
| nit | `HsLinkService.cs` | An upsert that wrote no row would have handed out a dead link without a word (not reachable today) | fixed: it throws |
| nit | comments, `using` order, file length, duplicate helper, rule texts, alias gap in the scan | | fixed |

## 3. Drift & Tech Debt Watch

- **The application still connects as a superuser**: isolation rests on the query filter, the conditions in raw SQL and the foreign keys. Trigger: slice 30 (row-level security), before a second tenant can exist.
- **The scan is a text scan, not a SQL parser**: it fails for what it cannot read, but a new kind of statement may need a new rule. Trigger: the first raw SQL with a form it does not know.
- **By-id lock tests cannot fail from a missing tenant condition**, because PostgreSQL pushes EF's filter into them; the scan covers those, and two lock tests (email claim, employees named in a request) were seen failing. Trigger: an EF or PostgreSQL upgrade.
- **The tenant filter in the portal's H&S reads is a second layer**: those reads are bound to the link's owner, so a test fails only when the owner check is broken too.
- **A sub-agent's report was wrong about one test.** Briefs for fix runs now ask for the test's file and line and the failure message seen. Trigger: any fix run after an audit.
- **Before deploying**: slice 36 must be live, and the migration is rehearsed on a restored copy of a production backup. A rollback does not revert the database. Result of the rehearsal: to be added here.

## 4. Time & Token Usage

- **Agent time**: 2:41 up to Human Gate 2 = the Main Session's active time + waiting on background work.

```text
Session c5b3f6f4-ff01-4333-bde1-79d70fec5dd3  2026-12-16 21:34Z → 2026-12-17 00:23Z (wall 2 h 48 min)
  First prompt: Read .ai/current-plan.md and execute the current cycle
  Branches: main, feat/39-tenant-data-isolation
  Models: claude-opus-5-5
  Active 8 min 7 s | 45 requests | 54 tool calls | output 41,084 | fresh input 211,834 | cache read 6,927,705
  Wall split: active 8 min 7 s | waiting on the human 7 min 3 s | waiting on background work 2 h 33 min
  Time per tool: Bash 45× 2 min 33 s | SendMessage 3× 0 min 6 s | Agent 4× 0 min 2 s | ToolSearch 1× 0 min 0 s
      0 min 32 s  Bash: Read the full suite result, rebuild and test the edited classes
      0 min 12 s  Bash: Mark slice 39 in progress and close the CI open item
      0 min 10 s  Bash: Show which CI jobs failed and their errors
      0 min 10 s  Bash: Show the plan's uncommitted change and outline
       0 min 9 s  Bash: Update the backend, verification and golden-sample rules
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | Sonnet | contract freeze | 11:08 | 190,379 | 50 |
| `backend-dev` | Sonnet | implementation | 1:05:37 | 164,777 | 218 |
| `backend-dev` | Sonnet | audit fixes | 56:59 | 61,521 | 189 |
| `backend-dev` | Sonnet | last findings | 10:35 | 107,232 | 48 |
| `code-auditor` | Opus | audit | 7:14 | 260,246 | 34 |
| `code-auditor` | Opus | second round | 1:53 | 354,143 | 13 |
| `code-auditor` | Opus | third round | 1:01 | 41,248 | 2 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 3 | +3986 / −66 |
| tests | 76 | +2893 / −212 |
| docs | 6 | +79 / −6 |
| production | 50 | +477 / −111 |

Hand-written production files: 50 (+477 / −111)
```
