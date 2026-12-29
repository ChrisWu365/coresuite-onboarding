# Slice 52 retrospective: Paged lists

- **Slice doc**: `docs/slices/52-paged-lists-and-global-search.md` (AC-52.*)
- **Branch(es)**: `feat/52-paged-lists` (#7), `fix/52-sonar-filter` (#10)
- **Delivered**: 2026-12-29 (autonomous mode; the human approved the merge from a summary, not a code review)

Written after the merge by the coordinator session, from the state file, the audit reports and the transcripts.

## 1. Human Steering & Architectural Decisions

- **Human**: global search moved to slice 59, to keep the slice small; the comparison and the retrospective postponed.
- **Decided by the agent**: the other 7 gate decisions. The two that matter most: an email is found only by its whole address (a partial match would weaken the encryption), and a separate `employees/choices` for dialogs.
- **The gate review found that Caddy writes the address of failed requests to its log**, which would have held search text. The check of that fix led to slice 61.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `employees-page.tsx`, `candidates-page.tsx` | A tab click straight after typing could miss, because the counts vanished and the tabs moved | fixed: a stale count keeps its width |
| should-fix | `pager.tsx` | Next lost the keyboard focus and announced nothing | fixed |
| should-fix | `docs/design/README.md` | Still said "no pagination" | fixed |
| Main Session | list search | A NUL character in the search answered 500 | fixed: 400 |
| Main Session | both lists | Tab counts vanished on every load | fixed |
| nit | 6 places | Counts from three statements, weak waits in tests, others | fixed |
| CI on main | new test | SonarCloud S7727, a function passed directly to `.filter` | fixed in #10 |

## 3. Drift & Tech Debt Watch

- The email log has the same focus defect in Next (older than this slice): open item in the plan.
- The speed test has a fixed limit of 300 ms; the slowest median was 67 ms locally. Trigger: it fails on a slow runner.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 2:51 = active 0:23 + waiting on background work 2:28.

```text
Session 4f7d64d0-8837-4341-a24d-182bcb434431  2026-12-28 20:32Z → 2026-12-28 23:24Z (wall 2 h 51 min)
  Branches: main, worktree-feat-52-paged-lists, feat/52-paged-lists, fix/52-sonar-filter
  Models: claude-opus-5-6
  Active 23 min 6 s | 63 requests | 67 tool calls | output 53,107 | fresh input 333,483 | cache read 16,939,453
  Wall split: active 23 min 6 s | waiting on the human 0 min 0 s | waiting on background work 2 h 28 min
```

(First prompt and time per tool left out.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | opus | Gates 1a and 1b | 2:51 | 109,399 | 17 |
| `backend-dev` | sonnet | contract freeze | 5:36 | 101,079 | 16 |
| `backend-dev` | sonnet | implementation (resumed) | 37:34 | 237,332 | 49 |
| `frontend-dev` | sonnet | implementation | 40:57 | 217,841 | 48 |
| `code-auditor` | opus | audit | 3:36 | 215,205 | 24 |
| `backend-dev` | sonnet | audit fixes (resumed) | 3:04 | 243,854 | 3 |
| `frontend-dev` | sonnet | audit fixes (fresh) | 16:57 | 93,205 | 16 |
| `code-auditor` | opus | audit of the fixes (resumed) | 0:50 | 256,853 | 5 |
| `code-auditor` | opus | audit of #10 | 0:23 | 29,107 | 3 |

`git-committer` runs left out (19,000 to 38,000 tokens each).

### Improvement

- **Rework share**: 45 % = 623,019 / 1,394,476 sub-agent tokens, without `gate-reviewer`. Two resumed runs (500,707 tokens for 8 tool calls) make up most of it: the harness counts their earlier context again.
- **Largest avoidable cost**: the SonarCloud failure after the merge, as in slice 50.
- **Result of the last change** (`frontend-dev` item 6, browser behaviour first): one more slice; 2 defects of this kind (moving tabs, lost focus), found in the audit.
- **One change for the next slice**: none of its own; SonarCloud on pull requests (#12) covers the largest cost.

## 5. Diff Footprint

```text
Range: b01a508^1..b01a508

| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +637 / −35 |
| tests | 72 | +1675 / −259 |
| docs | 10 | +302 / −11 |
| production | 36 | +1028 / −338 |

Hand-written production files: 36 (+1028 / −338)
```
