# Slice 42 retrospective: Recovery and company name

- **Slice doc**: `docs/slices/42-recovery-and-company-name.md` (ACs AC-34.17–34.22, AC-34.24, AC-42.1)
- **Branch(es)**: `feat/42-recovery-and-company-name`
- **Delivered**: 2026-12-23 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Reply-to address**: set by the platform administrator on the tenant's platform page, optional, one address on any domain; the tenant cannot set it (recommended)
- **Two-factor reset**: from the tenant's member list on the platform page, applying to the global account; own account refused (recommended)
- **Replacement owner**: may be invited while owners exist, with a required reason; the `owner_exists` rule goes (recommended)
- **Sender display name**: the company name alone (`"Acme Ltd" <platform address>`), over "Acme Ltd via CoreSuite"; account emails keep the platform's sender (recommended)
- **Existing layouts**: unedited Default layouts get `{{CompanyName}}` by data migration; edited ones stay. Slice kept whole, not split into recovery and company name (recommended)
- **Sender identity passed explicitly** at each of the seven HR send sites, over a decorator that reads the ambient tenant, because the background worker has no request tenant (recommended)
- **Gate 1b answers**: `deploy/reset-two-factor.sql` kept, reworded for the platform administrator's own account only; the owners' notice names the invited address, not the reason; `{{CompanyName}}` offered in every template (recommended)
- **Platform-made invitations marked** (`by_platform` + partial unique index) after the audit, over "pick the oldest pending Owner invitation": owner-made Owner invitations are now invisible to the platform (Main Session decision on a must-fix; within the approved ACs)
- **Gate 2** (human, 2026-12-23): approved; the sub-agent budget and the lock-timeout fix branch approved; the intermittent H&S 404 stays an open item (recommended)
- **Stuck sub-agent and timebox** (human, 2026-12-23): a fix agent ran over 2 hours without a report; the human asked whether to keep waiting. Stopped it; the Main Session investigated the intermittent test failure with a 30-minute limit, then with added failure detail and one more gate 2 run (recommended)
- **Fail fast on lock waits** (human question, 2026-12-23): locks are kept where they guard an invariant; proposed instead a `lock_timeout` / `statement_timeout` on the application connection as its own fix branch after this slice; approved at Gate 2 as `fix/42-lock-timeout` (recommended)

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `Identity/Features/Platform/PlatformData.cs:54` | `OpenOwnerInvitationAsync` used `SingleOrDefault` over all pending Owner-role invitations; once the owner rule was lifted, two owner-made Owner invitations gave a 500 on the platform company page, and the platform could see, resend and revoke invitations the owners made | fixed: `TenantInvitation.ByPlatform`, migration `Slice42PlatformInvitations` (backfill from history rows, `ux_tenant_invitations_platform`), `OpenPlatformInvitationAsync`; `PlatformOwnerMadeInvitationTests` |
| should-fix | `PlatformTwoFactorResetTests.cs` | no concurrency test for two administrators resetting the same member | fixed: parallel test, seen failing without the stamp check (500 instead of 409) |
| should-fix | `PlatformReplyToTests.cs` | no test for CR/LF header injection in the reply-to address | fixed: three cases added; the validator already refused them |
| nit | `reset-two-factor-dialog.tsx:15` | comment named AC-34.20/21 instead of AC-34.24 | fixed |
| nit | `frontend/e2e/recovery.spec.ts` | no E2E of a successful replacement send or reset (the E2E stack sends no email) | not a defect: covered by integration and unit tests |
| nit | `TwoFactorSetUpTests.cs:194` | test name said "no route" after the platform reset route was allowed | fixed: renamed, AC-34.24 trait added |
| nit | `PlatformOwnerMadeInvitationTests.cs:63` | tagged AC-34.8 only | fixed: AC-34.18 added |
| nit | `HsPortalKit.cs:22` | the failure message is built even on success | not a defect: test-only cost, kept for the diagnosis in §3 |

The changed assertions in `PlatformOwnerTests` and `owner-card.test.tsx` were judged by both audits as rule changes for AC-34.17, not weakenings.

## 3. Drift & Tech Debt Watch

- **Intermittent 404 on an H&S link** (`PortalCompanyNameTests.Each_link_shows_the_name_of_the_company_that_owns_it_not_the_other_companys`): failed once in the first full gate 2 run (NotFound right after a fresh link), then passed alone, with the link tests, in the whole compliance collection and in the second full run. Ruled out: other collections (own container), the email worker (off in tests), regenerate committing late (commits before answering), blocked tenant or employee (403). Root cause unknown. `HsPortalKit.GetPortalOkAsync` now prints the refusal body and which company's link failed. Trigger: the next failure, in CI or locally, names the cause; fix it then.
- **No bounded lock waits**: 17 places take row locks and no connection sets `lock_timeout` or `statement_timeout`; a stuck wait lasts until the 5-minute test hang guard, or forever in production. Approved at Gate 2 as the fix branch `fix/42-lock-timeout`, right after this merge.
- **Owner notice email**: names the invited address but not the reason; an owner who wants the reason has no screen for it (the history is not shown to tenants). Trigger: an owner asks why.
- `deploy/reset-two-factor.sql` remains for the platform administrator's own account; it duplicates `ResetMemberTwoFactorHandler`'s effects in SQL. Trigger: any change to what a reset removes must change both.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 2:16 = 41 min active + 1 h 34 min waiting on background work (one Main Session, figures at the time of writing).

```text
Session 927234e6-9367-44bd-b881-6eb7794ba710  2026-12-22 05:19Z → 2026-12-22 11:50Z (wall 6 h 30 min)
  First prompt: <ide_opened_file>The user opened the file d:\1_Projects\github\human-resource-management\docs\design
  Branches: main, feat/42-recovery-and-company-name
  Models: claude-opus-5-5
  Active 41 min 55 s | 104 requests | 89 tool calls | output 64,481 | fresh input 354,194 | cache read 16,914,600
  Wall split: active 41 min 55 s | waiting on the human 4 h 14 min | waiting on background work 1 h 34 min
  Time per tool: Bash 74× 25 min 10 s | SendMessage 2× 0 min 12 s | Agent 6× 0 min 4 s | Edit 2× 0 min 2 s | ToolSearch 2× 0 min 0 s | TaskStop 1× 0 min 0 s | Write 1× 0 min 0 s
      10 min 1 s  Bash: Gate 2: full backend test suite to scratchpad file
      10 min 0 s  Bash: Run the whole compliance collection with test names logged
      1 min 19 s  Bash: Run portal test alone, then with link-touching tests
      1 min 15 s  Bash: Shut down build server, then run gate 3 frontend checks
      0 min 42 s  Bash: Rebuild and run the two touched test classes
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `general-purpose` | Sonnet | prototype boards | 3 min 33 s | 121,590 | 15 |
| `backend-dev` | Sonnet | contract freeze + implementation | 30 min 5 s | 323,200 | 107 |
| `frontend-dev` | Sonnet | implementation | 16 min 0 s | 151,838 | 51 |
| `code-auditor` | Sonnet | audit | 2 min 54 s | 138,783 | 28 |
| `backend-dev` | Sonnet | audit fixes, then gate 2 failures (stopped) | 41 min 52 s (over 2 h wall) | 100,687 | 39 |
| `code-auditor` | Sonnet | second-round audit (fresh) | 1 min 13 s | 50,164 | 9 |

### Improvement

- **Rework share**: 17% = 150,851 (fix run + second audit) / 886,262 sub-agent tokens.
- **Largest avoidable cost**: the resumed fix agent ran for over two hours of wall time without a report on an intermittent test it could not reproduce; it was stopped by the human's question, and the Main Session spent another ~35 minutes and one extra 22-minute gate 2 run. Cause: no time or tool-call budget in the brief.
- **Result of the last change**: full gate 2/4 output to a scratchpad file: keep. Both gate 2 failures were read with their messages from the file the first time; the second gate 2 run was needed for the fixes and the added diagnosis, not to see a message.
- **One change for the next slice** (approved at Gate 2, made in this slice): every sub-agent brief carries a budget (45 minutes or 60 tool calls); an agent that reaches it stops and reports what it found and what it would try next. File: `.claude/agents/backend-dev.md`, `frontend-dev.md` (and a line in `docs/rules/reference/tests-and-briefs.md`). Also tried: a fresh `code-auditor` for the second round (the plan's "next candidate"): 50k tokens, 9 tool calls, three nits; keep.

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 9 | +4679 / −19 |
| tests | 43 | +2503 / −43 |
| docs | 12 | +611 / −13 |
| production | 58 | +996 / −175 |

Hand-written production files: 58 (+996 / −175)
```
