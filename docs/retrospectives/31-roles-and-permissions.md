# Slice 31 retrospective: Roles and permissions

- **Slice doc**: `docs/slices/31-roles-and-permissions.md` (ACs AC-31.1-31.10, 31.15-31.17, 31.21, 31.25; the others moved to slice 40)
- **Branch(es)**: `feat/31-roles-and-permissions`
- **Delivered**: 2026-12-17 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **The slice was split at Gate 1b**: roles and the permission check here, withholding the values in slice 40, because together they were too large to review. Safe in between: nobody can be made a `Member` before slice 33 (recommended)
- **The permission check lives in `TenantMiddleware`**, next to the tenant check, instead of an ASP.NET Core policy handler: one query, and the order 401, tenant, permission, 404 comes by itself. The price is a little custom security code (recommended)
- **`me` returns role and permissions per company**, not only for a selected one; it saves a second request at every page load (recommended)
- **`Member` does not see tax code and KiwiSaver** (slice 28 showed them openly), because a tax code can reveal a student loan or a second job (recommended)
- **Candidate links only for members with all three permissions for details**: the link opens everything the candidate entered. Built in slice 40 (recommended)
- **Past-due banner for owners only**; replaces "every member" of AC-37.11 (recommended)
- **A log of who viewed sensitive details** was added to the launch checklist and planned as slice 41, directly after slice 40. The human decided this after asking whether the design follows industry practice.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `version-history.tsx` | A `Member` saw Download on H&S versions, which the server always refuses; a new test pinned the mistake | fixed |
| must-fix | `candidate-documents.tsx`, `employee-documents.tsx` | After a refused upload the refetch of `me` unmounted the form together with its message | fixed |
| should-fix | `TokenPrincipalFactory.cs` | The global role was still read and written into tokens | fixed; the server still accepts the empty `roles` scope until slice 32 |
| should-fix | `TenantAccessTests.cs` | No test proved that the global role gives nothing: no test account held it | fixed |
| should-fix | `PermissionRouteTests.cs` | A wrong area on a route went unnoticed, because every system role can read every area | fixed; proven with a deliberate break |
| should-fix | `area-access.ts` | The page guard was case-sensitive and the router is not (`/Candidates`) | fixed, decided from the route id |
| nit | `TenantMiddleware.cs` | `[AnyMember]` won over a named permission | fixed |
| nit | various | Unused members, stale "Admin role" wording, a false comment, indentation, rules not written down, an incomplete open item | fixed |

Second round: passed, no new findings.

Found by the Main Session while checking a fix: removing the `roles` scope from the server would have signed everyone out at deploy, because `oidc-client-ts` sends the stored scope list with every refresh. The sub-agent had concluded the opposite from the server code alone. A test now covers a session from before the slice.

## 3. Drift & Tech Debt Watch

- **`roles` scope**: accepted by the server without effect. Trigger: slice 32, at the earliest 14 days after this slice is deployed.
- **File downloads need `sensitive_data.read` for every kind of file**, templates and H&S documents included. Trigger: slice 40.
- **Custom roles**: some dashboard tasks and activity rows name people to a role without `employees.read`, and a few dialogs list records of another area. No system role is affected. Trigger: slice 35.
- **Deploy**: the migration makes every existing member an `Owner`. Check `identity.tenant_members` first.
- **Test first was skipped again** by `backend-dev` for the dashboard and the removal of the global role (as in slice 37). The dashboard tests were proven with a deliberate break; for the global role the audit found that no test could fail. Ask for the failing run in the brief.
- **Size estimate**: about 100 production files were estimated for slices 31 and 40 together; 31 alone has 93. A permission that reaches every screen touches every screen: count the buttons, not the features.
- **Main chunk 476 kB** (warning at 500 kB; 474 kB after slice 37).

## 4. Time & Token Usage

- **Agent time**: 1:36 up to Human Gate 2 (active 14 min + waiting on background work 1 h 21 min). "Waiting on the human" includes the pause of a usage limit.

```text
Session d559cde3-fd3b-49ef-8b32-f8023d03e285  2026-12-17 07:26Z → 2026-12-17 10:05Z (wall 2 h 38 min)
  First prompt: <ide_opened_file>The user opened the file d:\1_Projects\github\human-resource-management\docs\retros
  Branches: main, feat/31-roles-and-permissions
  Models: claude-opus-5-5
  Active 14 min 30 s | 60 requests | 82 tool calls | output 67,368 | fresh input 319,534 | cache read 14,270,145
  Wall split: active 14 min 30 s | waiting on the human 1 h 2 min | waiting on background work 1 h 21 min
  Time per tool: Bash 58× 6 min 47 s | mcp__claude-artifacts__get_artifact 1× 2 min 1 s | SendMessage 5× 0 min 48 s | Agent 5× 0 min 11 s | mcp__claude-artifacts__publish_files 1× 0 min 5 s | Read 5× 0 min 5 s | mcp__claude-artifacts__read_file 2× 0 min 1 s | ToolSearch 2× 0 min 1 s | mcp__claude-artifacts__list_files 1× 0 min 1 s | TaskStop 1× 0 min 0 s
       2 min 2 s  Bash: Find how prototypes are shown and how large past slices were
       2 min 1 s  Bash: Read the candidate detail and dashboard prototype code
       2 min 1 s  mcp__claude-artifacts__get_artifact: (no description)
      0 min 32 s  Bash: Verify the frozen contract and record it
      0 min 22 s  SendMessage: (no description)
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | Sonnet | contract freeze | 6:52 | 145,318 | 40 |
| `backend-dev` | Sonnet | implementation | 28:23 | 293,001 | 101 |
| `frontend-dev` | Sonnet | implementation | 35:32 | 304,393 | 117 |
| `code-auditor` | Opus | audit | 6:52 | 340,774 | 32 |
| `backend-dev` | Sonnet | audit fixes (fresh context) | 7:06 | 70,330 | 19 |
| `backend-dev` | Sonnet | keep the `roles` scope | 9:17 | 77,429 | 22 |
| `frontend-dev` | Sonnet | audit fixes (fresh context) | 12:34 | 107,226 | 41 |
| `code-auditor` | Opus | second round, after a usage limit cut off the first try | 1:32 | 32,351 | 4 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +1000 / −77 |
| tests | 58 | +2136 / −90 |
| docs | 17 | +494 / −28 |
| production | 93 | +1320 / −521 |

Hand-written production files: 93 (+1320 / −521)
```
