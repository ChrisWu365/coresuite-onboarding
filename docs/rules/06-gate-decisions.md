# Gate decisions: what is decided without the human

Status: **autonomous mode is on** (human, 2026-12-29), so section 0 applies and wins over the rest of this file. Sections 1 to 3 apply alone again when the human ends it or the product gets its first real client.

## 0. Autonomous mode
1. The agent decides everything, also the topics of section 1. It never waits for the human.
2. **Only limit: real money.** Do not buy, subscribe, start a cloud resource or do anything else that adds a cost. Choose a free option. If none exists, build the part that is free and note the rest.
3. Choose the root-cause fix, or the option that is easy to change later. For law and privacy, look up the official source, choose the cautious option, and note it as "not checked by a lawyer".
4. The procedure of section 3 still runs. An answer of `HUMAN`, or a disagreement that stays open, is decided by the agent and goes into the notes. Prototypes are still made and committed; nobody has to approve them.
5. Gate 2: when every quality gate and the audit pass, commit, merge and push without waiting. Then watch the pipeline and fix a failure. An audit finding is fixed or scheduled, never accepted (`AGENTS.md` §3.4).
6. What only the human can supply (a password, an account, an administrator right) is noted. Finish the slice without it where possible. If it cannot be finished, mark it `BLOCKED` in the plan with the reason and end the session; the next one takes the next `TODO` slice.
7. A tool call that is denied is not done another way: note it. Deploys are not part of a slice and stay a manual step.
8. **Notes**: add to `docs/human-notes.md`, newest slice first, only what the human should know: the decision, why, and how to undo it. Mark legal, privacy and data-loss items. At most ten short lines per slice, in plain English; routine decisions stay in the slice doc. No secrets or personal details.

## 1. Always the human
Ask, with a recommendation, when a decision touches any of these. When in doubt, it does.
- Law, contracts, employment rules, or how long data is kept.
- Privacy, or who may see or change sensitive data; roles and permissions.
- Money: running cost, prices, paid services.
- A new package, tool or outside service.
- Data loss, or a change that cannot be undone, such as a migration that drops or rewrites data.
- Product scope: adding, dropping, splitting or reordering slices, or changing a confirmed acceptance criterion.
- A new or changed screen: the human sees its prototype before it is built.
- A business rule that neither the PRD nor a confirmed acceptance criterion states.
- Accepting a known defect or risk, or any workaround.
- Weakening a gate, an audit, a test or this policy.

## 2. Decided without the human
Only when all three hold: an established practice exists and is named, the decision is easy to undo, and it is a root-cause fix. "Industry standard" without a named practice or source is not a reason.

## 3. Procedure for Gates 1a and 1b
1. The Main Session writes the draft (acceptance criteria, or design and prototype) with a numbered list of decisions. Each has the options, the established practice, the choice, and *root-cause fix* or *workaround*.
2. It spawns a fresh `gate-reviewer` with the paths and that list. The reviewer answers `AGREE`, `DISAGREE` or `HUMAN` for each decision and names decisions missing from the list.
3. All `AGREE` and nothing from section 1: the gate passes. The acceptance criteria are marked `CONFIRMED (gate policy, <date>)`.
4. `HUMAN`, or a `DISAGREE` that the Main Session does not accept: ask the human those questions only, in one round, and wait. An accepted `DISAGREE` changes the draft and is reviewed once more; there is no third round, the human decides instead.
5. Every decision goes into a `## Gate decisions` section of the slice doc: decision, reason, and who decided (policy or human). Gate 2 shows this list, and the human can reverse any of it there.

A passed gate is never reported as the human's approval.
