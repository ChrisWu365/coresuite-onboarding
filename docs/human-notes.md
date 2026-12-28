# Notes for the human

What the agents decided while you were away and you may want to know. Newest first. Nothing here waits for you: the work goes on, and every decision can be changed later. The rule is in `docs/rules/06-gate-decisions.md` §0.

## Before the first real client

- **Legal**: a New Zealand employment lawyer checks every item marked *Legal* below.
- End autonomous mode (`AGENTS.md` §4).

## Slice 49: Closing a candidate after signing (2026-12-29)

- HR can close a candidate who signed, with one of three outcomes. **Waits for your merge**: the background session may not merge or push to `main`, so the work is a draft pull request from `feat/49-closing-after-signing`. Not deployed. To undo after the merge: revert the merge commit; undoing the migration deletes the recorded outcomes (*data loss*).
- *Legal*, not checked by a lawyer: someone who accepted an offer already counts as an employee in New Zealand (Employment Relations Act 2000, sections 5 and 6). The app only records what happened and never says that the agreement ended. The law text was read in search results, not on the official page.
- *Legal*: "a condition was not met" is only safe when the signed agreement states that condition. The sample agreement now has a heading for it; a company's own template must be checked.
- *Privacy*: everyone who can open the candidate sees the outcome and the note, for example "right to work". The chosen condition is stored encrypted. Notes are not encrypted, like every note before this slice; for "another condition" the note names it.
- Closing cancels an unsent "onboarding complete" email, and the candidate can no longer download the signed documents. HR sends copies when asked.
- Fixed on the way: HR could overwrite the signed agreement PDF of a candidate with an upload (possible since slice 14).
- `node scripts/e2e.mjs` now also works from a git worktree.
- The decisions are in "Gate decisions" in `docs/slices/49-closing-after-signing.md`; you approved none of them.

## Slice 48: First-run set-up and work flow (2026-12-29)

- Merged and pushed by the agent, not deployed. To undo: revert merge commit 6600692; there is no migration.
- *Legal*: H&S declarations signed without documents before this slice keep the old sentence "I have read ... the documents above".
- If the "Discard changes?" dialog cannot load, the browser's own box asks and preselects "OK" (discard).
- Grafana's port can be moved with `GRAFANA_PORT`; the browser tests take a free port by themselves.
- 13 of 22 decisions passed without you: "Gate decisions" in `docs/slices/48-first-run-setup-and-work-flow.md`.
