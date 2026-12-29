# Slice 35 retrospective: Custom roles

- **Slice doc**: `docs/slices/35-custom-roles.md` (AC-35.*)
- **Branch(es)**: `feat/35-custom-roles` (#9)
- **Delivered**: 2026-12-29 (autonomous mode; the human approved the merge from a summary, not a code review)

Written after the merge by the coordinator session, from the state file, the audit reports and the transcripts.

## 1. Human Steering & Architectural Decisions

- **Decided by the agent**: all 9 gate decisions; four of them (permissions, privacy) the human would normally decide.
- **Who manages candidates must also see personal details, health answers and pay**: the invited address gets a link that opens all of them. This closes the open item of slice 46.
- **Included permissions are worked out on save, not on read**: no role gains access without somebody seeing it.
- **Human**: started it while 52 and 54 ran; postponed the comparison and the retrospective.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | migration `Down` | A rollback after the first custom role would break the app for its holders | fixed: `Down` stops with a clear message |
| should-fix | `role-sheet.test.tsx` | The test did not check that `me` and the members are read again | fixed |
| should-fix | `role-form.tsx`, `roles-page.tsx` | A copied query key | fixed |
| should-fix | `docs/rules/01-backend-dotnet.md` | The rules for a new permission were in no rule file | fixed |
| should-fix | `RolesAssignTests.cs` | Resend and revoke above one's own role untested | fixed |
| nit | `DocumentAccess` | A file opens without the `read` of its area | not a defect: gate decision 9 |
| nit | 7 places | Invisible characters in names, comments, others | fixed |
| CI | `TenantRoleTests` | Expected only system roles in the default tenant, which all tests share | fixed: compares the system roles there, exact for a new tenant |

## 3. Drift & Tech Debt Watch

- A later rule about included permissions does not reach roles that are already stored: it needs its own data change.
- AC-31.20 (inviting without seeing pay) can no longer be reached by a stored role; its check stays as a second layer.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 2:04 = active 0:36 + waiting on background work 1:28.

```text
Session 3a5ab47c-9033-43d6-b9bb-4ac5a1df65a1  2026-12-28 21:06Z → 2026-12-28 23:10Z (wall 2 h 4 min)
  Branches: main, worktree-35-custom-roles, feat/35-custom-roles
  Models: claude-opus-5-6
  Active 36 min 12 s | 65 requests | 77 tool calls | output 61,476 | fresh input 298,540 | cache read 15,785,503
  Wall split: active 36 min 12 s | waiting on the human 0 min 0 s | waiting on background work 1 h 28 min
```

(First prompt and time per tool left out.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | opus | Gates 1a and 1b | 2:06 | 128,381 | 16 |
| `backend-dev` | sonnet | contract freeze | 5:51 | 144,282 | 23 |
| `frontend-dev` | sonnet | implementation | 12:45 | 142,470 | 19 |
| `backend-dev` | sonnet | implementation (resumed) | 27:44 | 288,002 | 31 |
| `code-auditor` | opus | audit | 3:56 | 265,847 | 33 |
| `backend-dev` | sonnet | audit fixes (fresh) | 10:29 | 124,042 | 17 |
| `frontend-dev` | sonnet | audit fixes (fresh) | 7:29 | 67,024 | 11 |
| `code-auditor` | opus | audit of the fixes (fresh) | 1:34 | 118,917 | 15 |

`git-committer` runs left out (19,000 to 38,000 tokens each).

### Improvement

- **Rework share**: 27 % = 309,983 / 1,150,584 sub-agent tokens, without `gate-reviewer` (slice 49: 32 %).
- **Largest avoidable cost**: one CI run lost to a test that assumed an untouched default tenant.
- **Result of the last change** (`FieldEncryptionBindingTests` and `TenantDataMigrationTests` in the contract freeze): keep; no failure from the new columns (slice 49: 2).
- **One change for the next slice**: none.

## 5. Diff Footprint

```text
Range: 765da24^1..765da24

| Category | Files | Lines + / − |
|---|---|---|
| generated | 6 | +2115 / −17 |
| tests | 29 | +1819 / −9 |
| docs | 8 | +379 / −5 |
| production | 59 | +1583 / −68 |

Hand-written production files: 59 (+1583 / −68)
```
