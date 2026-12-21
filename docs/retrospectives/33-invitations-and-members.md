# Slice 33 retrospective: Invitations and members

- **Slice doc**: `docs/slices/33-invitations-and-members.md` (ACs AC-33.1–33.24)
- **Branch(es)**: `feat/33-invitations-and-members`; before it, on `main`: `fix/32-e2e-password-restore`, `fix/40-withheld-value-match`
- **Delivered**: 2026-12-22 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Gate 1a**: link by email only (no copy button), 7 days, members shown by email, invitation page as a server-rendered `/account` page, AC-33.23 for lost access; ACs revised for slice 32 (two-factor for everyone) before the gate (recommended).
- **Gate 1b**: leaving reloads into another company of the person, the "no company" page only when none is left; "Open CoreSuite" opens the joined company through `?company=`; one slice of about 50 files (recommended).
- **Row locks on `identity` tables**: raw `FromSql` locks (`FOR NO KEY UPDATE` on the tenant row, `FOR UPDATE` on invitations), with `TenantSourceRules` extended to `identity` tables, over a no-op `ExecuteUpdate` lock that the developer had used after an exemption of the scan was blocked; written into `docs/rules/01` §5 (recommended).
- **AC-33.24 added at the audit**: a non-Owner resending or revoking an Owner invitation gets 403 (recommended).
- **Migration re-scaffolded** for the 256-character email cap instead of a second corrective migration; the human allowed `dotnet ef migrations remove --force` after auto mode refused it to the sub-agent (recommended).
- **Timing test AC-18.10 narrowed to its subject** (one tenant's outbox turn, host started before the stopwatch) instead of a larger budget (recommended).
- **Main before the slice**: CI of the slice 32 merge was red. The E2E cleanup used `clearCookies()` (fixed with a new browser context), and a withholding test matched a pay rate inside a timestamp (fixed with a whole-value matcher, approved after the audit). The SonarCloud hotspot on HMAC-SHA1 in `Totp.Code` was marked "won't fix" by the human. A proposed rule to review new cryptography at Gate 1 with a review date was declined ("leave it") (against the recommendation: add that rule and a 2029 review date for HMAC-SHA1).

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `Members/TenantInvitation.cs:13` | Invitation email allowed 320 characters, `AspNetUsers.Email` holds 256: accepting a longer address was a 500 | fixed: 256 in constant, column, validator; migration re-scaffolded; test reads the user column width |
| should-fix | `Features/Members/InvitationAccess.cs:25` | Owner-invitation refusal for non-Owners had no backend test | fixed: AC-33.24 tests, mutation shown |
| should-fix | `InviteMember.cs:88` | Unique-index catch reached only by chance | fixed: deterministic held-insert test, mutation shown |
| should-fix | `components/ui/action-dialog.tsx`, `invite-dialog.tsx` | Second form mechanism beside React Hook Form + Zod | fixed: invite and change role on RHF + Zod; `ActionDialog` confirm-only |
| should-fix | `Members/InvitationToken.cs`, link builders | Copy of `CandidateToken`; fourth copy of the `App:PublicUrl` logic | fixed: `SharedKernel/LinkToken.cs`, `PublicUrl.cs` |
| should-fix | `InviteMember.cs`, `ResendInvitation.cs` | Send block duplicated | fixed: `InvitationMail` |
| should-fix | `role-select.tsx:35` | Default role chosen by comparing the name "Member" | fixed: no role preselected |
| should-fix | `Members/MemberLocks.cs` | No-op `UPDATE` locks: differ from 01 §5 and the design, write a row version per lock | fixed: option A (see §1) |
| nit | several | Stale stub comment, blank lines, a drive-by rename, a weak AC-33.7 comparison, a test-only variable, a singleton registration | fixed |
| not a defect | `features/hr/members/` | Members screens under `hr`, not a module of their own | not a defect: they reuse `hr/shared` (status badge, date format, field); see §3 |

## 3. Drift & Tech Debt Watch

- **Start-up seeding scales with tenants**: every host start seeds email templates and runs a backfill for every tenant (`Hr/DependencyInjection.cs`). The slice's tests add about 45 tenants to the shared test database. The local integration suite now takes about 17 minutes (about 5.5 before, measured in an earlier slice), and AC-18.10 broke because it timed a host start. Trigger: slice 34 (tenants created at run time seed themselves), or the CI integration jobs passing about 10 minutes.
- **Unexplained hang**: the first full gate 2 run sat idle for about 6 hours; three later runs (with `--blame-hang-timeout`) finished. Trigger: any further hang, when the blame output names the test.
- **Members screens in `features/hr/`**: moving them needs `StatusBadge`, `formatNzDate` and `Field` moved out of `hr/shared` first. Trigger: a second non-HR area with screens.
- **Tenant row locks**: change role, remove and leave take `FOR NO KEY UPDATE` on `identity.tenants`; slice 34 (AC-34.13) can use the same lock or a version token.
- **`tenant_invitations.invited_by` has no foreign key** (history fact; empty inviter email when the account is gone).
- **No browser test accepts an invitation** (the E2E stack sends no email): the launch checklist item stays, one invitation accepted by hand for a new and for an existing account.
- **Size**: 84 hand-written production files against about 50 estimated and the 60-file threshold. About 20 of them are the S4 extraction (2–7 lines each), and the frontend took 31 against 19 (company-access pages, leave dialog, `?company=`).

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 4:07 = active 0:59 + waiting on background work 3:07 (one Main Session; the 6-hour hang is counted by the script as waiting on the human).

```text
Session a4fbdeaa-3a4c-4a35-83cd-102d5e5e65e4  2026-12-18 06:03Z → 2026-12-21 22:55Z (wall 88 h 51 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/33-invitations-and-members, fix/32-e2e-password-restore, fix/40-withheld-value-match
  Models: claude-opus-5-5
  Active 59 min 29 s | 163 requests | 143 tool calls | output 101,948 | fresh input 1,824,959 | cache read 34,955,382
  Wall split: active 59 min 29 s | waiting on the human 84 h 44 min | waiting on background work 3 h 7 min
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `general-purpose` | Sonnet | Gate 1b prototype | 3:34 | 122,650 | 15 |
| `backend-dev` | Sonnet | contract freeze | 10:46 | 109,784 | 31 |
| `backend-dev` | Sonnet | implementation (resumed) | 44:55 | 248,421 | 92 |
| `frontend-dev` | Sonnet | implementation | 28:22 | 229,823 | 92 |
| `code-auditor` | Sonnet | audit | 6:22 | 220,979 | 48 |
| `backend-dev` | Sonnet | audit fixes (fresh) | 28:27 | 189,954 | 62 |
| `frontend-dev` | Sonnet | audit fixes (fresh) | 5:33 | 55,861 | 11 |
| `backend-dev` | Sonnet | AC-18.10 test scope | 3:03 | 35,996 | 12 |

Fix branches on `main` (not counted below): two `code-auditor` runs (22,003 and 30,850 tokens) and two `git-committer` runs (18,312 and 20,065).

### Improvement

- **Rework share**: 23% = 281,811 tokens after the first pass (backend and frontend audit fixes, the AC-18.10 test) / 1,213,468 sub-agent tokens of the slice.
- **Largest avoidable cost**: the first full gate 2 run hung for about 6 hours unnoticed. Its command printed only at the end, had no hang timeout, and I reported it as "still running" without checking the test host. Next came two more 17-minute runs on a wrong hypothesis (tenant count in the outbox) before the start-up seeding was found by reading the code.
- **Result of the last change**: an E2E step that needs a signed-out browser opens a new context: keep. Gate 4 had one rerun, caused by a spec written before the role default changed, not by sign-in state. The `clearCookies()` pitfall broke main's CI in the slice 32 spec and was fixed the same way.
- **One change for the next slice**: gate 2 runs with a hang guard, `dotnet test backend/CoreSuite.slnx --blame-hang-timeout 5m --blame-hang-dump-type none`, in AGENTS.md §5 gate 2, so a stuck test ends the run with its name instead of holding it silently. It adds a guard and removes nothing.

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 6 | +2712 / −0 |
| tests | 54 | +2616 / −71 |
| docs | 12 | +539 / −20 |
| production | 84 | +2451 / −141 |

Hand-written production files: 84 (+2451 / −141)
```
