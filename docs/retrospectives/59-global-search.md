# Slice 59 retrospective: Global search

- **Slice doc**: `docs/slices/59-global-search.md` (ACs AC-59.1–59.18)
- **Branch(es)**: `feat/59-global-search`
- **Delivered**: draft pull request 2026-12-30. Gate 2 is not passed: the coordinator asks the human before the merge.

## 1. Human Steering & Architectural Decisions

The human approved the start of the slice and its brief. All other decisions were made by the agent (autonomous mode) and none is approved by the human. The full list is in the slice doc.

- **One read endpoint that asks for each area's permission itself**: chosen over one request per area, which would show five loading states and need five cancellations. An area without permission is `null` and nothing is read for it.
- **Documents are H&S documents and contract templates**: files of a person are left out, because a file name can hold health details.
- **Former people are found too, after the current ones**: the box is often used to look up somebody who left.
- **The text lives in component state only**: a link to a list hands it over in the history entry, never in an address.
- **The box closes before it navigates** (found by the `gate-reviewer`): the one unsaved guard then asks over the page and remembers the right focus.
- **A changed access empties the typed text too**: against the `gate-reviewer`, because the brief demands it.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `use-search-box.tsx` | Back or Forward left the box open over another page | fixed |
| should-fix | `search-options.ts` | Document groups did not say how many match | fixed |
| should-fix | `use-global-search.ts` | "Still searching…" at once for a text that was slow before | fixed |
| should-fix | `search-opening.test.tsx` | The no-permission shortcut test could not fail | fixed |
| should-fix | `SearchCancellationTests.cs` | The log could be read before the request was over | fixed (`RequestEnd.cs`) |
| should-fix | search tests | History entry behind and the query cache not asserted | fixed |
| should-fix | `search-results.tsx` | Sonar S7727 | fixed |
| nit | `search-options.ts`, `use-chunk.ts`, `search-dialog.tsx` | Hand-written payload shape, chunk loading twice, a press beside an option took the focus | fixed |
| should-fix | `docs/rules/01-backend-dotnet.md` | Second audit: a new sentence was not true for the Identity module | fixed |
| nit | `search-forgetting.test.tsx`, `search-back.test.tsx` | Second audit: a repeated line, an assertion that cannot fail | fixed; not audited again |

Found by the Main Session in Chromium, not by a test or the audit: characters typed right after the first opening were lost while the chunk loaded. Fixed by fetching the chunk in the background.

## 3. Drift & Tech Debt Watch

- "mahu" does not find "Māhuta", as in the lists (AC-52.4). Trigger: a customer asks; it is then changed in `ListSearch` for both.
- No index supports the search. Trigger: a company well above 2,000 employees or 3,000 candidates, or `SearchSpeedTests` coming near 300 ms.
- What a limited member sees in the box is tested against the api and in jsdom, not in a browser (the E2E stack sends no email, as in slice 55).

## 4. Efficiency & Next Improvement

### Usage

Measured before the commit. The time before a lost connection is included.

```text
Session eb60f3f1-5d94-4192-9e30-45ec03a29ef6  2026-12-30 07:24Z → 2026-12-30 08:33Z (wall 1 h 8 min)
  First prompt: Build slice 59 (global search), docs/slices/59-global-search.md, from Phase 1 to a draft pull reques
  Branches: main, worktree-59-global-search, feat/59-global-search
  Models: claude-opus-5-6
  Active 14 min 47 s | 42 requests | 70 tool calls | output 63,012 | fresh input 442,728 | cache read 9,532,981
  Wall split: active 14 min 47 s | waiting on the human 0 min 0 s | waiting on background work 53 min 44 s
  Time per tool: Bash 54× 6 min 38 s | WebSearch 3× 0 min 30 s | SendMessage 1× 0 min 18 s | Agent 6× 0 min 9 s | EnterWorktree 1× 0 min 7 s | Read 3× 0 min 0 s | ToolSearch 1× 0 min 0 s
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | see agent file | gates 1a and 1b, two looks | 3 min | 149,806 | 19 |
| `backend-dev` | see agent file | contract and implementation | 17 min | 170,633 | 35 |
| `frontend-dev` | see agent file | implementation | 14 min | 136,714 | 22 |
| `code-auditor` | Sonnet | first audit | 3 min | 129,515 | 16 |
| `frontend-dev` | see agent file | audit fixes | 21 min | 112,029 | 24 |
| `code-auditor` | Sonnet | second audit | 2 min | 97,730 | 12 |

### Improvement

- **Rework share**: about 26 % (210,000 of 796,000 tokens).
- **Largest avoidable cost**: the frontend fix run (112,029 tokens). Its two main causes, Back while the box is open and typing while its chunk loads, were missing from the design; the first was only reported as a gap by `frontend-dev`.
- **Result of the last change** (slice 55 proposed that the design says how an open page learns of a changed access): keep. The design named the `X-Access-Version` flow, and the audit found no stale result, only missing assertions.
- **One change for the next slice**: proposed, not made: "the design of a dialog or box that opens over any page says what Back does while it is open and what happens to keys pressed while its code loads". File: `docs/rules/02-frontend-react.md`. Judge it by audit findings about navigation and focus.

## 5. Diff Footprint

Measured before the commit, working tree against `main`.

```text
Range: main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +570 / −0 |
| tests | 24 | +1695 / −3 |
| docs | 11 | +390 / −9 |
| production | 25 | +1016 / −31 |

Hand-written production files: 25 (+1016 / −31)
```
