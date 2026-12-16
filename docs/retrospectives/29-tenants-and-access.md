# Slice 29 retrospective: Tenants and access

- **Slice doc**: `docs/slices/29-tenant-foundation.md` (ACs AC-29.5, 29.7-29.11, 29.30, 29.33, 29.34, 29.37, 29.38, 29.41, 29.42)
- **Branch(es)**: `feat/29-tenant-foundation`
- **Delivered**: 2026-12-17 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Split**: the planned slice 29 (about 75 production files) became 29 (tenants and access) and 39 (data isolation), so that the access check and the data migration each get a full review (recommended)
- **Refuse, never guess**: a request without a tenant is refused even for a user with one company, at the cost of one page reload after the deploy. The human asked whether this is industry practice before accepting it (recommended)
- **Rights given once**: `ADMIN_EMAIL` counts at first set-up only; a lost right is given back with `deploy/restore-admin.sql` (recommended)
- **No foreign key from `hr` to `identity.tenants`** (for slice 39): chosen over the textbook foreign key to keep the module boundary (recommended)
- **Email worker takes turns** of at most 100 jobs per tenant (for slice 39) (recommended)
- **First company by name, a plain page for a user without one**, until the switcher of slice 37 (recommended)

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `IdentitySeedingTests.cs` | The check that only one administrator exists after a restart was loosened, because the new test kit adds administrators to the shared database | fixed: the original assertions run in `TenantSeedingTests` on their own database |
| should-fix | `TenantSeedingTests.cs`, `docs/rules/03` | Three new test hosts in one test, and a stale host count in the rules | fixed: one host, rule text corrected |
| nit | `deploy/README.md` | The recovery command broke on an apostrophe in the email, and the title promised to end a password lock | fixed |
| nit | `docs/rules/05-golden-sample.md` | The planned line about tenants was missing | fixed |
| nit | `IdentitySeeder.cs` | Two instances starting for the first time together could both create the administrator | not a defect: one api container, the unique email stops the second, which restarts and continues |
| nit | Identity and Hr `DependencyInjection.cs` | `AuditInterceptor` is registered in both modules | not a defect: each module registers what it needs |
| should-fix (Main Session, before the audit) | `frontend/src/api/me-api.ts` | `/me` was reloaded in the background after 60 s: a failure replaced the whole page, and a new company earlier in the alphabet silently became the active one | fixed: chosen once per page load, three tests |
| should-fix (gate 3) | five page tests | They left `/me` unanswered, so the page never opened; three more could pass on the company loader's "Loading…" | fixed: `mockUnansweredApi`, and a text of its own for the company loader; changed after the audit, covered by the full gate run |

## 3. Drift & Tech Debt Watch

- **Data is not separated yet**: every member still sees all data. Harmless while only one tenant exists. Trigger: slice 39, which must ship before slice 34 can create a tenant.
- **The administrator right is still in the token** (up to 15 minutes old); only membership is checked live. Trigger: slice 31.
- **A changed membership list shows after a reload**; the server refuses a removed member at once. Trigger: the switcher of slice 37.
- **Finbuckle 10.2.2**: v11 needs a paid licence for commercial use. Trigger: the move to a newer .NET, or the end of fixes for 10.x. EF Core's own query filters are the alternative.
- **Frontend targeted checks missed three page tests**, because a change in the root route reaches every page. Trigger: any later slice that touches `__root.tsx` runs all of `src/features` in its targeted checks.
- **Deploy**: slice 36's human steps (keys, deploy, trial restore) come first.

## 4. Time & Token Usage

- **Agent time**: 1:04 up to Human Gate 2 = the Main Session's active time + waiting on background work.

```text
Session 7ab2edb6-ec2e-43f5-8609-7cd4d20fe1f4  2026-12-16 19:09Z → 2026-12-16 20:38Z (wall 1 h 29 min)
  First prompt: <ide_opened_file>The user opened the file d:\1_Projects\github\human-resource-management\.env in the
  Branches: main, feat/29-tenant-foundation
  Models: claude-opus-5-5
  Active 34 min 6 s | 41 requests | 53 tool calls | output 58,558 | fresh input 268,749 | cache read 8,291,083
  Wall split: active 34 min 6 s | waiting on the human 24 min 31 s | waiting on background work 30 min 45 s
  Time per tool: Bash 44× 25 min 58 s | Write 1× 0 min 24 s | SendMessage 3× 0 min 19 s | Agent 3× 0 min 6 s | ToolSearch 1× 0 min 0 s
      6 min 50 s  Bash: Gates 1 and 2: backend build and full test suite
      5 min 56 s  Bash: Gate 3: frontend lint, types, tests and build, plus script tests
      5 min 41 s  Bash: Gate 4: browser tests against the isolated stack
      4 min 48 s  Bash: Fix the test setup and rerun the whole frontend gate
      0 min 24 s  Write: d:\1_Projects\github\human-resource-management\deploy\restore-admin.sql
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | Sonnet | contract freeze | 5:20 | 86,449 | 21 |
| `backend-dev` | Sonnet | implementation | 27:22 | 183,189 | 63 |
| `backend-dev` | Sonnet | audit fixes | 2:44 | 196,869 | 7 |
| `frontend-dev` | Sonnet | implementation | 8:48 | 53,396 | 18 |
| `frontend-dev` | Sonnet | fix: background reload | 13:01 | 60,017 | 23 |
| `code-auditor` | Sonnet | audit | 2:23 | 112,932 | 17 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +815 / −8 |
| tests | 22 | +1212 / −67 |
| docs | 11 | +212 / −57 |
| production | 29 | +500 / −25 |

Hand-written production files: 29 (+500 / −25)
```
