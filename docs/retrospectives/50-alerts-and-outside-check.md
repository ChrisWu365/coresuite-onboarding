# Slice 50 retrospective: Alerts and outside check

- **Slice doc**: `docs/slices/50-alerts-and-outside-check.md` (AC-50.*)
- **Branch(es)**: `feat/50-alerts-and-outside-check` (#6), `fix/50-sonar-sort` (#8)
- **Delivered**: 2026-12-29 (autonomous mode; the human approved the merge from a summary, not a code review)

Written after the merge by the coordinator session, from the state file, the audit reports and the transcripts.

## 1. Human Steering & Architectural Decisions

- **Decided by the agent, not by the human**: all 13 gate decisions (slice doc, "Gate decisions"). The review changed two of them and added three.
- **Alerts go out as email through the existing Resend account**, not through a new service: no new account, secret or cost.
- **The outside check uses its own SSH key that can only list backups**: the existing fetch key in GitHub could have downloaded every backup.
- **Human**: run in parallel with 52 and 54; postpone the comparison and the retrospective.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `scripts/outside-check.mjs` | A backup list that hangs hid "the site is down" | fixed: time limit, each problem printed at once |
| should-fix | `docker-compose.yml` | Grafana did not start with a named `EMAIL_FROM` and no Resend key (reproduced) | fixed |
| should-fix | `deploy/README.md` | Steps for the `monitoring` secrets incomplete | fixed |
| should-fix | `scripts/workflows.test.mjs` | No test named AC-50.13 | fixed |
| nit | 6 places | Old claims about backups, a late duplicate-key check, others | fixed |
| CI on main | new script | SonarCloud S2871, `sort()` without a compare function | fixed in #8 |

## 3. Drift & Tech Debt Watch

- GAP-50.2: nothing reports that Grafana or Resend itself has stopped. Slice 57 (now in its scope).
- Never tried: a real alert email, and `outside-check.yml` on GitHub. Trigger: the first deploy.
- GitHub switches the check off after 60 days without activity in the repository.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 1:42 = active 0:38 + waiting on background work 1:04.

```text
Session 720a11e4-6bae-4682-9639-005eaf1619a2  2026-12-28 20:32Z → 2026-12-28 22:14Z (wall 1 h 41 min)
  Branches: main, worktree-50-alerts-and-outside-check, feat/50-alerts-and-outside-check, fix/50-sonar-sort
  Models: claude-opus-5-6
  Active 37 min 42 s | 46 requests | 57 tool calls | output 63,544 | fresh input 243,503 | cache read 9,374,428
  Wall split: active 37 min 42 s | waiting on the human 0 min 0 s | waiting on background work 1 h 4 min
```

(First prompt and time per tool left out.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | opus | Gates 1a and 1b | 2:08 | 80,513 | 10 |
| `code-auditor` | opus | audit | 3:38 | 109,820 | 15 |
| `code-auditor` | opus | audit of the fixes (resumed) | 0:23 | 128,290 | 4 |
| `code-auditor` | opus | audit of #8 | 0:13 | 30,794 | 2 |

`git-committer` runs left out (19,000 to 38,000 tokens each).

### Improvement

- **Rework share**: not comparable; the Main Session wrote the code itself (scripts and configuration), so only audits ran in sub-agents.
- **Largest avoidable cost**: the SonarCloud failure after the merge: a second branch, pull request and two pipeline runs. SonarCloud ran only on `main`.
- **Result of the last change** (tests for a new column): did not apply, no migration.
- **One change for the next slice**: SonarCloud on pull requests. Made in #12.

## 5. Diff Footprint

```text
Range: e2cb484^1..e2cb484

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 0 | +0 / −0 |
| docs | 8 | +153 / −17 |
| production | 17 | +529 / −28 |

Hand-written production files: 17 (+529 / −28)
```
