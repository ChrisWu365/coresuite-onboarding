# Slice 37 retrospective: Tenant status and screens

- **Slice doc**: `docs/slices/37-tenant-status-and-screens.md` (ACs AC-37.1-37.13 and AC-29.12, 29.13, 29.14, 29.26, 29.27, 29.29, 29.31, 29.32)
- **Branch(es)**: `feat/37-tenant-status-and-screens`; before it `fix/30-scram-iterations` (red quality gate of slice 30's merge)
- **Delivered**: 2026-12-17 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **An expired tenant behaves exactly like a suspended one**, portal links and emails included (recommended)
- **A new browser tab opens the company used last in this browser** (AC-37.9): chosen over a choice per tab only, as the draft had it, because a record opened in a new tab would not be found (recommended)
- **The blocked page replaces an open page at once**, although unsaved input is lost (recommended)
- **The past-due banner is shown to every member and cannot be closed**: roles come with slice 31 (recommended)
- **No warning before the expiry date** (recommended)
- **The texts say "your CoreSuite provider"** without contact details, until the first outside customer (recommended)
- **Switching company is a full page load**: chosen over clearing the cache in place, because query keys carry no tenant (recommended)
- **Rule changed at Gate 2**: `AGENTS.md` §3.1 names the one access rule and its three callers instead of "only in the central guard", because the email worker gets its tenants from the directory (recommended)
- First slice with a prototype at Gate 1b. It was approved unchanged, and the built screens were compared with it in a browser.

## 2. Code Auditor Findings

Two audit rounds. No way past the access check was found.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `tenant-gate.tsx` | When the open company left the user's list, the app moved to another company in place, with the first one's data still cached | fixed: always a page load |
| should-fix | `company-menu.tsx` | Choosing the current company reloaded the app and lost unsaved input | fixed |
| should-fix | `tenant-gate.tsx` | "Used last" was not updated when the user returned to an older tab | fixed: also written on focus |
| should-fix | `TenantStatusTests.cs` | Property test ran fewer than the 1,000 cases the rules ask for | fixed |
| should-fix | `company-access.test.tsx` | 315 lines | fixed: split |
| should-fix | `docs/rules/01`, `02` | Sentences on the guard, portal links, email worker and shell became untrue | fixed |
| nit | `tenant-gate.tsx`, `use-remember-tenant.ts` (round 2) | A first company opened in place had no access-lost detection; returning to the window could undo a switch that was still loading | fixed, each test seen failing first |
| nit | guard, `me`, sidebar, comments, focus, test title | Tracked reads, an empty gap, untrue comments, focus lost on the blocked page | fixed |
| contract review (Main Session) | `Tenant.cs` | The access rule compiled an expression tree on every admin request | fixed: one plain method |

## 3. Drift & Tech Debt Watch

- **`backend-dev` skipped the failing-tests-first step** and said so. Seven deliberate breaks (mutations) were run afterwards and each was caught. Trigger: if it happens again, ask for the red run in the brief.
- **A membership removed while a page is open** is noticed only with the next lost-access answer or reload; until then requests fail with `tenant_forbidden`. Trigger: slice 33, which removes members.
- **One more query per portal request** (the tenant of the link); not measured. Trigger: a latency alert on the portals.
- **The past-due banner is read once per page load** (AC-37.11), so a tab left open shows an old state. Trigger: slice 34, if status changes often.
- **No browser test covers switcher, banner or blocked page** (AC-37.5), because no screen can create these states. They were looked at once by hand with faked API answers. Trigger: AC-34.16.
- **Main chunk 474 kB** of Vite's 500 kB warning (464.6 kB after slice 25). Trigger: the next addition to the shell.

## 4. Time & Token Usage

- **Agent time**: 1:35 up to Human Gate 2 = the Main Session's active time + waiting on background work. It includes the fix of slice 30.

```text
Session 35a87e02-0b73-448c-b2ef-e183b696439a  2026-12-17 04:41Z → 2026-12-17 07:10Z (wall 2 h 29 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/37-tenant-status-and-screens, fix/30-scram-iterations
  Models: claude-opus-5-5
  Active 21 min 37 s | 55 requests | 70 tool calls | output 59,019 | fresh input 322,352 | cache read 12,778,541
  Wall split: active 21 min 37 s | waiting on the human 54 min 9 s | waiting on background work 1 h 13 min
  Time per tool: Bash 49× 10 min 29 s | Agent 6× 0 min 20 s | SendMessage 3× 0 min 15 s | mcp__claude-artifacts__publish_files 1× 0 min 5 s | ToolSearch 2× 0 min 3 s | mcp__claude-artifacts__guide 1× 0 min 3 s | mcp__claude-artifacts__get_artifact 1× 0 min 3 s | mcp__claude-artifacts__read_file 3× 0 min 2 s | mcp__claude-artifacts__list_files 1× 0 min 1 s | Read 2× 0 min 0 s
      4 min 35 s  Bash: Wait for the backend test run to finish
       2 min 5 s  Bash: Write failing tests for R1 and R2, fix them, run tests
      0 min 40 s  Bash: Raise the iteration count, update its tests and build
      0 min 22 s  Bash: Move the misplaced comment and re-check the file
      0 min 18 s  Bash: Click through the prototype states and take screenshots
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `code-auditor` | Opus | fix/30 audit | 1:19 | 56,661 | 7 |
| `git-committer` | Haiku | fix/30 commit | 1:41 | 19,760 | 2 |
| `backend-dev` | Sonnet | contract freeze | 4:03 | 60,527 | 18 |
| `backend-dev` | Sonnet | implementation | 18:25 | 156,442 | 54 |
| `backend-dev` | Sonnet | mutation checks | 31:43 | 172,614 | 68 |
| `frontend-dev` | Sonnet | implementation | 26:54 | 174,977 | 54 |
| `code-auditor` | Opus | audit | 3:54 | 206,257 | 25 |
| `frontend-dev` | Sonnet | audit fixes (fresh context) | 15:14 | 71,905 | 22 |
| `code-auditor` | Opus | second round | 0:53 | 244,182 | 4 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +704 / −3 |
| tests | 23 | +1592 / −95 |
| docs | 13 | +369 / −21 |
| production | 39 | +690 / −73 |

Hand-written production files: 39 (+690 / −73)
```
