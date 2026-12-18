# Slice NN retrospective: <slice name>

- **Slice doc**: `docs/slices/NN-<name>.md` (ACs AC-NN.1–NN.n)
- **Branch(es)**: `feat/<slice>-<keyword>`
- **Delivered**: YYYY-MM-DD (Human Gate 2 approved)

Written once per slice by the Main Session right before Human Gate 2 (AGENTS.md §7). High signal only: what a future slice should know. Leave out anything the code, the tests or `git log` already say.

## 1. Human Steering & Architectural Decisions

Key trade-offs chosen at Human Gate 1 (option chosen, option rejected, why). Mistakes or blind spots the human caught and corrected, at either gate. New or changed rules the human added to `docs/rules/`. Every decision line ends with `(recommended)` when the human took the agent's recommendation, or `(against the recommendation: <what the agent proposed>)` when not, so overrides can be listed with a text search.

- **<decision>**: chosen ... over ... because ... (recommended)

## 2. Code Auditor Findings

Real defects only: correctness, security, concurrency, data integrity, rule or architecture drift. Severity `must-fix` / `should-fix` / `nit`. Resolution: `fixed`, `deferred → <slice>` (and listed in §3), `accepted by the human` (only after the human explicitly accepted it) or `not a defect` (with the reason).

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| | `path:line` | | |

## 3. Drift & Tech Debt Watch

Compromises, deferred edge cases and accepted residual risks, each with the trigger that should make a future slice revisit it. "None" if none.

-

## 4. Efficiency & Next Improvement

### Usage

Raw output of `node scripts/session-usage.mjs <session-id-prefix>` (one block per Main Session of the slice), then the sub-agent runs as the harness reported them.

- **Agent time**: <h:mm> = the Main Session's active time + waiting on background work (from `session-usage.mjs`), summed over the slice's Main Sessions, i.e. start to merge without human time.

```text
<paste session-usage output>
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | | implementation | | | |
| `frontend-dev` | | implementation | | | |
| `code-auditor` | | audit | | | |

### Improvement

Goal: less time and fewer tokens in the next slice at the same quality. Slices differ in size, so one result is a hint, not proof.

- **Rework share**: <n>% = sub-agent tokens after the first pass (audit fixes, repeated audits, late mutation checks, redone work) / all sub-agent tokens of the slice. Work on other branches is left out.
- **Largest avoidable cost**: one, with its cause and its numbers. "None" if none.
- **Result of the last change**: <the change>: keep / revert / one more slice, because <numbers before and after; must-fix findings and CI failures before and after>.
- **One change for the next slice**: what, and the file that controls the behaviour (agent file, rule or script). "None" if nothing is worth changing. It never removes or weakens a gate, an audit or a test.

## 5. Diff Footprint

Raw output of `node scripts/diff-size.mjs main...<branch>` (before the merge) or `node scripts/diff-size.mjs <merge>^1..<merge>` (after it).

```text
<paste diff-size output>
```
