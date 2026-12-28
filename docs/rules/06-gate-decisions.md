# Gate decisions: what is decided without the human

Status: **on trial in slice 48** (human, 2026-12-28). Until the human makes it permanent, every other slice uses Human Gates 1a and 1b as `AGENTS.md` §4 describes them. Gate 2, the merge and every deploy always belong to the human.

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
