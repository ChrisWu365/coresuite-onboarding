# Slice 62 retrospective: Activating several candidates

- **Slice doc**: `docs/slices/62-bulk-activation.md` (ACs AC-62.1–62.19)
- **Branch(es)**: `feat/62-bulk-activation`
- **Delivered**: draft pull request 2026-12-31 (autonomous mode; not merged, the coordinator asks the human)

Decisions and their reasons are in the slice doc ("Gate decisions"), the lock tables in `.ai/slices/62.md`. This file holds only what a later slice should know.

## 1. Human Steering & Architectural Decisions

The human approved the start and set the goals; every decision was the agent's (`docs/rules/06-gate-decisions.md` §0). The gate review disagreed with 3 of 12 decisions and found six more problems in the design; all were accepted.

- **One transaction per person**, not one for all as in slice 53: an activation is independent of the others, and rows are held for milliseconds. (agent)
- **Parts of 25 sent by the page** instead of a background job: progress and "Stop" cost nothing, and no request comes near a time limit. (agent)
- **After an error the server looks again under a lock** and says "activated", "not activated" or "unknown". Only a run of this dialog, never a check, takes people out of the selection. (agent)
- **The former employee's record is locked before the H&S documents**: the gate review found a deadlock of three parties in the first design. (agent)

## 2. Code Auditor Findings

Backend: 0 must-fix, 7 should-fix, 6 nits; the fixes: 3 should-fix, 2 nits. Frontend: 0 must-fix, 6 should-fix, 8 nits; the fixes: 4 should-fix, 5 nits; the last round: 1 should-fix, 2 nits, all in tests, fixed by the Main Session and not audited again.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `BulkActivateHandler.cs`, `CandidateActivation.cs` | A row the server cannot see after a broken connection counted as "failed" or "not found"; now "unknown", and logged | fixed |
| should-fix | `DatabaseBusy.cs` (new) | Which database errors mean "busy" was written three times | fixed: one helper |
| should-fix | `BulkActivationLimits.cs` | A singleton that tests could change | fixed: immutable, replaced by the test host |
| should-fix | `bulk-frame.tsx` | The second half of a double click pressed "Stop" or "Cancel", or landed beside the dialog and closed it | fixed, checked in Chromium |
| should-fix | `use-activation-run.ts`, `activation-views.tsx` | A failed "Check again" said "nobody else was activated" and dropped the names; people of the first run stood under "not activated" | fixed |
| should-fix | `activation-views.tsx` | The result was not in the permanent live region | fixed |
| should-fix | tests, 9 places | Tests that could not fail, fixed sleeps, a maximum as a limit, queued emails left for other tests | fixed |
| nit | 15 places | Texts for one and for nobody, focus on "Stop", files in `shared/` with one user, log lines, names | fixed |

**Found in the old code**: two activations at the same moment that shared a completed H&S document could deadlock (`40P01`, answer 500). Seen against the old code, fixed by locking the documents before the acknowledgements are inserted. A deadlock now also answers 503 ("try again") everywhere.

**Lock tests seen failing without their lock** (`docs/rules/03` §3): listed in `.ai/slices/62.md`.

## 3. Drift & Tech Debt Watch

- **A connection that dies right after the COMMIT answers "unknown"**, although the person is activated: the pool hands the dead connection to the second read. "Check again" shows the truth. Revisit if "unknown" is seen in practice.
- **Closing the connection after an error has no test that proves it.** The test with a really ended connection also passes without it. It is kept against a state nobody could reproduce (an open connection without its company).
- **500 people take 20 s on the developer machine**; the server was not measured. Every request still stops starting people after 20 s, and the page goes on with the rest.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 2 h 4 min until this file was written (before the pull request and its CI run).

```text
Session 86980dc3-b5cb-4266-9792-efa983671314  2026-12-30 10:32Z → 2026-12-30 12:36Z (wall 2 h 4 min)
  First prompt: Build slice 62 (activating several candidates), docs/slices/62-bulk-activation.md, from Phase 1 to a
  Branches: main, feat/62-bulk-activation
  Models: claude-opus-5-6
  Active 23 min 28 s | 62 requests | 84 tool calls | output 80,768 | fresh input 471,412 | cache read 13,424,776
  Wall split: active 23 min 28 s | waiting on the human 0 min 0 s | waiting on background work 1 h 40 min
  Time per tool: Bash 65× 11 min 10 s | Agent 10× 0 min 38 s | WebSearch 2× 0 min 16 s | SendMessage 4× 0 min 15 s | ToolSearch 2× 0 min 2 s | EnterWorktree 1× 0 min 1 s
      3 min 38 s  Bash: (no description)
      2 min 19 s  Bash: (no description)
       1 min 4 s  Bash: (no description)
      0 min 45 s  Bash: (no description)
      0 min 41 s  Bash: (no description)
```

The tokens of a resumed run are the running total of that agent.

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | default | Gates 1a and 1b | 3:16 | 186,096 | 28 |
| `gate-reviewer` | default | second round (resumed) | 0:45 | 202,321 | 3 |
| `backend-dev` | default | contract freeze | 5:18 | 102,264 | 22 |
| `backend-dev` | default | implementation (resumed) | 33:42 | 300,114 | 73 |
| `frontend-dev` | default | implementation | 22:04 | 186,030 | 34 |
| `code-auditor` | default | backend audit | 3:30 | 203,540 | 23 |
| `code-auditor` | default | frontend audit | 3:46 | 160,909 | 20 |
| `backend-dev` | default | audit fixes (fresh) | 14:49 | 128,502 | 21 |
| `code-auditor` | default | backend fixes (fresh) | 2:09 | 104,433 | 12 |
| `frontend-dev` | default | audit fixes (fresh) | 18:35 | 108,272 | 19 |
| `code-auditor` | default | frontend fixes (fresh) | 2:43 | 125,988 | 16 |
| `frontend-dev` | default | second fix round (resumed) | 11:20 | 131,730 | 7 |
| `code-auditor` | default | last pass (resumed) | 0:54 | 164,762 | 5 |
| `git-committer` | Haiku | checkpoint | 0:22 | 34,725 | 4 |

### Improvement

- **Rework share**: 38 % = 529,427 / 1,380,020 sub-agent tokens, without `gate-reviewer` and `git-committer` (slice 53: 44 %, slice 60: 28 %, slice 63: 30 %).
- **Largest avoidable cost**: the frontend fixes and their two audits (296,492 tokens). Most of it was one cause: the design did not say what the second half of a double click hits when a step replaces the buttons, and several tests sent events that a browser would not send.
- **Result of the changes proposed before**: the lock table (slice 53) and "seen failing without the lock" (slice 51) worked: no audit found a deadlock, and the table led to the old one in the single activation. Browser behaviour first (slice 59): no finding about Back or keys while code loads, but three about double clicks and focus. Keep.
- **One change for the next slice**: proposed, not made: "a dialog whose step replaces its buttons is tried in the installed Chromium with a real double click on every button that starts something, and a test of a press outside sends the press and the click". File: `docs/rules/02-frontend-react.md`. Judge it by audit findings about double clicks and tests that cannot fail.

## 5. Diff Footprint

Measured on the working tree before the pull request, against `main`.

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +608 / −14 |
| tests | 27 | +2455 / −62 |
| docs | 13 | +450 / −18 |
| production | 58 | +1963 / −583 |

Hand-written production files: 58 (+1963 / −583)
```
