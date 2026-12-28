# Slice 48 retrospective: First-run set-up and work flow

- **Slice doc**: `docs/slices/48-first-run-setup-and-work-flow.md` (ACs AC-48.1–48.23)
- **Branch(es)**: `feat/48-first-run-setup-and-work-flow`
- **Delivered**: 2026-12-29 (Gate 2 decided by the agent under the human's delegation, not yet reviewed by the human)

## 1. Human Steering & Architectural Decisions

All 22 decisions, with options and reasons, are in the slice doc under "Gate decisions". The human decided 9; the policy decided 13.

- **The checklist returns whenever a step is open again**, instead of a stored "hide". (recommended)
- **A member sees only the steps they may carry out.** (recommended)
- **The H&S warning is shown to everyone who may invite**, with a link only for `hs.manage`. (recommended)
- **Text of the H&S warning.** (recommended)
- **Cancel asks too** when the input was changed (changes AC-01.21). (recommended)
- **Declaration without documents corrected in this slice** (AC-48.23). PDFs signed earlier keep the old sentence. (recommended)
- **"Assign to a site" needs `sites.read` in both places.** (recommended)
- **Screens, design, and delivery as one slice.** (recommended)
- **Movable Grafana port**: `GRAFANA_PORT` with 3000 as the default, and `scripts/e2e.mjs` takes a free port. Chosen by the human's direction over reserving port 3000 in Windows by hand. The human asked for another fixed port; a free one was built, because Windows on this machine may reserve any port from 1024 up. (against the recommendation: administrator commands on the human's machine)
- **New rule, `AGENTS.md` §3 item 5**: an environment problem is fixed in the repository before the human is asked to change their machine. The human's idea.
- **Gate 2 by delegation** (2026-12-29): the human was away and told the agent to make the open decisions and keep notes. The agent took the Gate 2 decisions below; they are not the human's approval, and the human can reverse each one.

## 2. Code Auditor Findings

Three audits: the whole slice (1 must-fix, 7 should-fix, 6 nits), its fixes (2 should-fix, 2 nits), then the guard only (passed). Gate 4 found one more defect, listed last; the Main Session reviewed that fix.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `setup-checklist.tsx` | The first link opened "Page not found"; the type was `string` and no test followed the link | fixed: route literals, four hrefs asserted, the E2E spec checks each page |
| should-fix | `unsaved-provider.tsx` | Back then Forward while the question was open put address and page out of step | fixed |
| should-fix | `unsaved-provider.tsx` | If the question's chunk failed to load, the error page replaced the form | fixed: loaded early, with the browser's own question as fallback |
| should-fix | `assign-to-site-button.tsx` | A refused assignment removed the dialog and its message | fixed |
| should-fix | `playwright.config.ts` | `first-run` broke a second run on the same stack | fixed: only with `E2E_FRESH_STACK=1` |
| should-fix | three employee and candidate files, `WorkRights.CheckExpiry` | Copies of the visa rule | fixed: `WorkRights.VisaExpiredOn` |
| should-fix | tests | AC-48.1, 48.4, 48.10 and 48.13 not fully covered | fixed |
| should-fix | `docs/rules/02-frontend-react.md` | The guard was not in the rules | fixed |
| should-fix | `unsaved-provider.tsx` (audit 2) | An app move while a Back was held corrupted the browser history | fixed: the Back is undone first (`use-held-move.ts`) |
| should-fix | `unsaved-history.test.tsx` (audit 2) | A held link had no test | fixed |
| nit | store, focus, order of a using, one test that tested nothing, rule text, a comment | Eight nits in two audits | fixed; `backend/tests/TestResults` stays out of the commit |
| gate 4 | `file-input.tsx` | After "Remove", Cancel could still ask: Chromium empties the same `FileList` in place | fixed for every file field |

## 3. Drift & Tech Debt Watch

- **Fallback question** (kept by the agent under the delegation, for the human to confirm): the browser's own box, used only when our dialog cannot load, preselects "OK" (discard) instead of "Keep editing". A page cannot change that.
- **A save that finishes while "Discard changes" of a held Back is being answered**: the auditor found no way to reach it in the app. Revisit if a guarded form starts saving by itself.
- **Browsers**: only Chromium is tested. Revisit if customers report Firefox or Safari problems with file fields or Back.
- **Port 3000 for the local stack**: still the default. If Windows reserves it, set `GRAFANA_PORT` in `.env`.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 2:44 = active 0:17 + waiting on background work 2:27 (one Main Session, measured before Gate 2).

```text
Session 552f5123-2331-4431-9dd9-ad25a53d353f  2026-12-28 08:46Z → 2026-12-28 11:58Z (wall 3 h 11 min)
  Branches: main, feat/48-first-run-setup-and-work-flow
  Models: claude-opus-5-6
  Active 16 min 34 s | 81 requests | 106 tool calls | output 97,311 | fresh input 485,488 | cache read 15,575,401
  Wall split: active 16 min 34 s | waiting on the human 27 min 44 s | waiting on background work 2 h 27 min
```

(First prompt and time per tool left out.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | opus | Gate 1a | 5:01 | 147,408 | 20 |
| `gate-reviewer` | opus | Gate 1a, second round (resumed) | 0:36 | 160,458 | 3 |
| `gate-reviewer` | opus | Gate 1b | 3:33 | 231,941 | 28 |
| `gate-reviewer` | opus | Gate 1b, second round (resumed) | 0:30 | 252,027 | 3 |
| `backend-dev` | sonnet | contract freeze | 1:43 | 88,288 | 9 |
| `backend-dev` | sonnet | implementation (resumed) | 8:44 | 188,908 | 28 |
| `frontend-dev` | sonnet | implementation, part 1 | 20:07 | 216,913 | 36 |
| `frontend-dev` | sonnet | implementation, part 2 | 17:51 | 171,521 | 34 |
| `code-auditor` | opus | audit 1 | 3:59 | 264,782 | 30 |
| `backend-dev` | sonnet | audit fixes (fresh) | 2:19 | 52,605 | 8 |
| `frontend-dev` | sonnet | audit fixes (fresh) | 17:15 | 146,144 | 28 |
| `code-auditor` | opus | audit 2 | 3:01 | 158,997 | 22 |
| `frontend-dev` | sonnet | audit 2 fixes (resumed) | 8:38 | 173,915 | 8 |
| `code-auditor` | opus | audit 3, guard only | 2:00 | 86,591 | 10 |
| `frontend-dev` | sonnet | gate 4 fixes (fresh) | 12:38 | 82,172 | 18 |

Gates 1 and 2 passed on their first run. Gate 3 ran twice, because of the gate 4 fix, and passed both times. Gate 4, run 1: 46 passed, 2 failed, 2 did not run. Run 2 did not start: Windows had reserved port 3000. Run 3, with a free port: all 50 passed, and the telemetry check passed.

The auditor ran on Opus, as its agent file says, while the plan's environment facts ask for Sonnet; its token cost is therefore not comparable with slice 47.

### Improvement

- **Rework share**: 43 % = 700,424 / 1,630,836 sub-agent tokens, without `gate-reviewer` so that it compares with slice 47 (14 %). With it: 29 %.
- **Largest avoidable cost**: browser behaviour that the unit tests imitated wrongly. The guard's history was not tested with real sequences of Back and Forward, and the file test emptied the list by hand. Audits 2 and 3 with the fix between them, and the gate 4 fix: 501,675 tokens, 26 minutes of sub-agent time, and a second run of gates 3 and 4.
- **Result of the last change** (`backend-dev` item 6, outdated expectations): keep. Gate 2 failures caused by an outdated expectation: 0 (slice 47: 1).
- **Gate policy trial**: 13 of 22 decisions passed without the human. Two stops still needed the human: seven questions at Gate 1a, and the screens, design and slice size at Gate 1b. Must-fix findings that go back to a gate decision: 0. Decisions reversed by the human: none yet, the list is still open to them. Cost: 791,834 reviewer tokens, 10 minutes. The reviewer found two real gaps before any code: the untrue declaration, and visa-expired people blocking the queue. Recommendation: one more slice, with a shorter reviewer brief for Gate 1b. The human decides; until then the normal Gates 1a and 1b apply.
- **One change for the next slice** (made by the agent under the delegation): when code depends on what the browser itself does (history, file fields, focus), `frontend-dev` first checks that behaviour in the installed Chromium with a throwaway script, and a test operates the app's own control instead of setting the result by hand. File: `.claude/agents/frontend-dev.md` item 6. Judge it by defects of this kind found in the audit or at gate 4 (this slice: 3).

## 5. Diff Footprint

`node scripts/diff-size.mjs` (working tree against `main`, before this file was added):

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +379 / −0 |
| tests | 33 | +2872 / −5 |
| docs | 11 | +459 / −9 |
| production | 92 | +1176 / −172 |

Hand-written production files: 92 (+1176 / −172)
```
