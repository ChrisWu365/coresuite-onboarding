# Slice 53 retrospective: Bulk actions for employees

- **Slice doc**: `docs/slices/53-bulk-actions.md` (ACs AC-53.1–53.22)
- **Branch(es)**: `feat/53-bulk-actions`
- **Delivered**: draft pull request 2026-12-29 (autonomous mode; not merged, the coordinator asks the human)

Decisions and their reasons are in the slice doc ("Gate decisions"). This file holds only what a later slice should know.

## 1. Human Steering & Architectural Decisions

The human approved the start and set the goals; every decision was the agent's (`docs/rules/06-gate-decisions.md` §0).

- **Split**: activating several candidates became slice 62, because it creates people and needs its own lock and speed work. (agent)
- **A fixed list of ids** (at most 500) instead of "everyone who matches the filter": the set cannot grow after HR looked at it. (agent)
- **Per person, in one transaction, with a check first** (`validateOnly` runs the same code): established practice, and nothing is ever half done. (agent)
- **A rule instead of an idempotency table**: nobody is emailed who has a waiting email or got a link in the last 24 hours. It covers the double click, the repeated request and the second colleague. (agent)
- **The daily limit of the email provider is part of the outbox**: 80 link emails a day, 20 kept free, and a used-up limit is no failed attempt. Before, sending to 500 people ended with about 400 failed emails and blocked password resets. (agent)

## 2. Code Auditor Findings

First audit: 2 must-fix, 7 should-fix, 8 nits. Second: 1 must-fix, 3 should-fix, 2 nits. The gate review before the code found 2 deadlocks and 2 quota defects in the design, and 3 more lock cases in its second round.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `Hr/Outbox/EmailOutboxProcessor.cs`, `EmailOutboxQueue.cs`, `RegenerateHsLink.cs`, `RetryEmail.cs` | The sender claimed link jobs and then waited for people; with the new queue lock and the bulk site lock this made three deadlocks. A send also held up all link queueing of the company | fixed: the sender locks people before jobs, in two transactions; nobody waits for a job while holding the queue lock |
| must-fix | `bulk-actions/use-bulk-flow.ts` | After a server error during the action the dialog said "Nothing was changed", although it may have been saved | fixed: unknown result, "Check again" |
| must-fix | `BulkQuotaOutboxTests.cs` | A test that could only pass before 12:00 UTC | fixed: the test has its own clock; run with starts at 00:01:30, 11:59, 12:01 and 23:59:30 UTC |
| should-fix | `EmailQuota.cs` | Wrong count and wrong plan after a restart; an answer that crossed midnight could block a whole day | fixed |
| should-fix | `EmailOutboxTurns.cs` | The same companies came first every day | fixed (rotation); AC-53.19 now says what a late company gets |
| should-fix | `BulkSpeedTests.cs`, `BulkLockTests.cs`, `BulkSenderLockTests.cs` | A cold single measurement; no proof of the lock order by id; a helper that did not check that the request still waits | fixed |
| should-fix | frontend limits and form fields, `docs/rules/01` | Limits written three times, copied form fields, rule texts that contradicted the code | fixed |
| nit | 10 places, mostly the bar and the dialog | Wrong text for nobody done, lost focus after a 403, a failure alert that stayed for another list, leaving the page while saving, and others | fixed |

**Found by the first CI run** (E2E, flaky): a click on a checkbox straight after typing a search was lost, because the press took the focus out of the field, which sent the search and disabled the box. A real user would have lost the click too. Fixed in the page: the boxes are off until the rows are those of the typed search; the spec is unchanged. The audit of that fix (no must-fix) found one more: "Clear" while the list loads lost the focus; fixed.

**The second CI run was cancelled**: the test shard "compliance" passed its 25 minutes without naming a test. Measured locally: all 904 tests pass, none takes over 31 s, together 19.5 minutes (this slice: 25 tests, 52 s). On CI the shard needed 13 to 20 minutes before, and that runner also built about 50 % slower. So the likely cause is a slow runner on a shard that was too full; a hang on that runner cannot be ruled out, because CI had no hang guard and printed no test names. Changed: the shard runs on two runners (9 and 10 minutes locally), with a line per test and the hang guard, which will name the test if it was a hang after all. The limit was not raised.

**Lock tests seen failing without their lock** (`docs/rules/03` §3): employee lock and site lock of the site action, document lock, queue lock in bulk links, assignments, single email, copied link and both retries, the old activation loop (`40P01: deadlock detected`), the id order of people and documents (reversed order: `55P03`), and the three sender cycles against the old order (500 instead of 200).

## 3. Drift & Tech Debt Watch

- **Quota state lives in memory.** After a restart the emails of that day are unknown until the provider's next answer with a number, so link emails can use up the 20 reserved ones. Revisit when the api restarts often or runs twice.
- **Resend facts not documented**: whether a batch of 100 counts as 100, and whether batch answers carry the daily number. The code assumes the careful case. Check at the first real send.
- **The Resend SDK needs a scope, the sender is a singleton** (older than this slice): a host with scope validation, the default in Development, threw "Cannot resolve scoped service" in a test host. Not fixed here; for the next slice that touches email.
- **The unique-violation answer (409) of the bulk site action has no test**: the locks make it unreachable with ordinary requests.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 1 h 53 min until this file was written (measured before the pull request and its CI run).

```text
Session 6cf526d6-41ac-4a04-86a0-9ad8949bd0aa  2026-12-29 08:00Z → 2026-12-29 09:54Z (wall 1 h 53 min)
  First prompt: Build slice 53 (bulk actions), docs/slices/53-bulk-actions.md, from Phase 1 to a draft pull request.
  Branches: main, feat/53-bulk-actions
  Models: claude-opus-5-6
  Active 15 min 26 s | 49 requests | 73 tool calls | output 88,718 | fresh input 563,469 | cache read 9,986,834
  Wall split: active 15 min 26 s | waiting on the human 0 min 0 s | waiting on background work 1 h 38 min
  Time per tool: Bash 58× 5 min 22 s | Agent 7× 1 min 1 s | SendMessage 4× 0 min 20 s | WebSearch 2× 0 min 13 s | ToolSearch 1× 0 min 1 s | EnterWorktree 1× 0 min 0 s
      1 min 17 s  Bash: Fix and check the prototype logic in every state
      0 min 50 s  Bash: Create a one-at-a-time wrapper and install frontend packages
      0 min 43 s  Agent: Slice 53 contract freeze
      0 min 29 s  Bash: Record the frozen contract hash
      0 min 16 s  SendMessage: (no description)
```

Tokens of a resumed run are the running total of that agent, as the harness reports them; the difference to the row before is what the run added (assumed, the harness does not say so).

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `web-fetch` | default | Resend limits | 0:10 | 18,042 | 3 |
| `gate-reviewer` | Opus | Gates 1a and 1b | 2:40 | 146,164 | 19 |
| `gate-reviewer` | Opus | second round (resumed) | 0:36 | 166,758 | 2 |
| `backend-dev` | Sonnet | contract freeze | 4:35 | 112,567 | 18 |
| `backend-dev` | Sonnet | implementation (resumed) | 47:27 | 324,102 | 50 |
| `frontend-dev` | Sonnet | implementation | 20:19 | 179,816 | 33 |
| `code-auditor` | Opus | audit | 4:07 | 266,088 | 23 |
| `backend-dev` | Sonnet | audit fixes (fresh) | 16:31 | 157,506 | 28 |
| `frontend-dev` | Sonnet | audit fixes (fresh) | 14:09 | 122,880 | 23 |
| `code-auditor` | Opus | second audit (resumed) | 1:49 | 369,202 | 10 |
| `backend-dev` | Sonnet | last test fixes (resumed) | 8:17 | 179,573 | 4 |
| `code-auditor` | Opus | audit of the CI fix (fresh) | 1:07 | 61,655 | 5 |
| `code-auditor` | Opus | last fixes (resumed) | 1:38 | 120,728 | 6 |
| `code-auditor` | Opus | split of the CI shard (resumed) | 2:58 | 187,965 | 11 |

### Improvement

- **Rework share**: 44 % = 593,532 / 1,363,538 sub-agent tokens, without `gate-reviewer` and `web-fetch` (slice 56: 32 %, slice 54: 60 %).
- **Largest avoidable cost**: the sender deadlocks (most of the 179,573 tokens of backend fixes and of the second audit). The design named the lock order of the requests, but not what the background sender holds while it waits. Two rounds of gate review missed it too; the audit found it.
- **Result of the last change** (`frontend-dev` item 6, browser behaviour first): one more slice; 4 defects of this kind (Back while saving, focus on a button that was gone, a click lost to a blur, focus after "Clear"); audits found three, CI one. The change proposed in slice 56 (a detail page is keyed by its id) did not apply.
- **One change for the next slice**: proposed, not made: "a design that adds a lock has a table of every path, background workers included, that takes or waits for it: what it holds, what it waits for, and for how long". File: `docs/rules/06-gate-decisions.md`. Judge it by deadlock findings after the design.

## 5. Diff Footprint

Measured at the first commit of the branch, against `origin/main`.

```text
Range: origin/main...feat/53-bulk-actions

| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +1315 / −95 |
| tests | 29 | +2535 / −20 |
| docs | 13 | +498 / −15 |
| production | 67 | +2423 / −342 |

Hand-written production files: 67 (+2423 / −342)
```
