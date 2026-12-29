# Slice 51 retrospective: Customer data export

- **Slice doc**: `docs/slices/51-customer-data-export-and-deletion.md` (ACs AC-51.1–51.23)
- **Branch(es)**: `feat/51-data-export-and-deletion`
- **Delivered**: draft pull request 2026-12-30 (autonomous mode; not merged, the coordinator asks the human)

Decisions and their reasons are in the slice doc ("Gate decisions"). This file holds only what a later slice should know.

## 1. Human Steering & Architectural Decisions

The human approved the start and set the goals; every decision was the agent's (`docs/rules/06-gate-decisions.md` §0).

- **Split**: 51 is the export, 60 the deletion of a company, 63 the encryption of typed notes. (agent)
- **The ZIP is made while it is downloaded and never stored**: no copy of everybody's bank details waits on the server, and a full disk or a restart leaves nothing behind. Price: a broken download starts again. (agent)
- **A native download with a one-time cookie**, not `fetch`: Chromium held a 1.5 GB `fetch` in memory (measured, private context; Firefox not measured). (agent)
- **A minimum speed instead of a time limit**: a limit would have made the export of a large company impossible, and Kestrel's own rate limit restarts its grace period with every write. (agent, after two gate rounds)
- **Retention**: the company must keep the records, CoreSuite keeps nothing after it leaves. Most periods come from search excerpts; no lawyer checked them. (agent)

## 2. Code Auditor Findings

First audit: 3 must-fix, 9 should-fix, 10 nits. Second: 3 should-fix, 6 nits, and a race in a change that was still being made. Third: 2 should-fix (tests), 4 nits. The gate review before the code found about 20 points in its first round and 11 in its second.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `DataExport/ExportArchive.cs`, `ClientStream.cs` | .NET writes the directory at the end of a ZIP without a cancellation token: a reader that paused there held one of the two places for ever | fixed: every write ends with the watch token |
| must-fix | `DownloadDataExport.cs` | An export could stay "Running" (reader gone while the owners were told; database error at the end), which blocked the page | fixed: one way out, five tries; a `Running` row without a place reads as Failed |
| must-fix | `IdentityExportSource.cs` | The history named the operator for what a member did | fixed |
| should-fix | `SlowReaderRule.cs` | An honest reader just above the limit could be ended | fixed |
| should-fix | `DownloadDataExport.cs`, `ExportSlots.cs`, `PrepareDataExport.cs` | No access check after the wait for locks, wrong end state on an early cancel, no row lock at the end, places that came back to life, two requests that blocked each other | fixed |
| should-fix | `ExportReadme.cs`, `IdentityExportCatalogue.cs` | The README did not name everything left out, then one line was untrue | fixed |
| should-fix | `DataExport*Tests.cs` | Fixed sleeps, a helper that could hide a leaked place, a catalogue test blind to new schemas, buffers that differ on Linux, two missing lock tests, assertions that had become always true | fixed |
| nit | table over 30 MB at the minimum speed (N10) | One statement may last 10 minutes | kept as a rest risk, see §3; not accepted by the human |
| nit | the other 19 | Texts, names, comments, a shutdown recorded as "Stopped", a changed password that did not end a download | fixed |

**After the third audit** one line of production code changed (the loser of two simultaneous requests is ended at once); it has a test, and the last audit check read it.

**Found by the first CI run** (E2E passed): the committed `openapi.json` was not the one Linux builds, because a `<param>` text over several lines gets Windows line breaks from the compiler; the rule in `docs/rules/01` now says one line. And three tests that count the tables with row-level security (`DatabaseStartupTests`, `BackupRestoreTests`) still expected 19: they were not among the tests named for the local runs. The next slice that adds a table runs them too.

**Found by the second CI run** (all tests and E2E passed, coverage of new code 96 %): SonarCloud S6389, three times: a test wrote an invisible direction character directly into the source. It is an escape now (`\u202E`).

**Last audit check** (the CI fix and the line changed after the third audit): passed, two nits about a comment and a rule sentence, fixed. The test shard `compliance-platform` now takes 13 of its 25 minutes (before: 8).

**Tests that proved nothing**: the first lock test of the view log passed without the timeouts and without the retry, and the first lock test of the start passed without the lock. Only the mutation runs showed it.

**Seen failing without their protection**: the 2 s timeouts, the retry, the row locks at the start, at the end and for a new request, the second read of the list, the check of the place, the temp folder check.

## 3. Drift & Tech Debt Watch

- **Two slow but steady downloads block a third company** until they end. Revisit when companies complain about "busy".
- **A table over about 30 MB (compressed) fails for a reader at the minimum speed.** The view log grows by one row per person with every export, so it gets there first. Revisit when an export fails for this reason.
- **If the end of an export cannot be saved in five tries, a complete file reads as "Failed".** The safe direction.
- **The places are in memory**: a second api process would need them in the database.
- **Not tested through Caddy**: a cancelled download and an aborted one. The tests use Kestrel directly; the E2E spec covers only the complete download.
- **A company cannot delete an applicant it did not employ** (privacy principle 9). No slice yet.
- **A suspended company cannot export** until slice 60.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: see "active" plus "waiting on background work" below, up to the writing of this file.

```text
Session 2fe0f33b-efbb-46ab-89af-cd6e6eaac539  2026-12-29 11:57Z → 2026-12-29 15:19Z (wall 3 h 22 min)
  First prompt: Build slice 51 (customer data export and deletion), docs/slices/51-customer-data-export-and-deletion
  Branches: main, feat/51-data-export-and-deletion
  Models: claude-opus-5-6
  Active 21 min 28 s | 57 requests | 96 tool calls | output 86,881 | fresh input 731,367 | cache read 10,979,242
  Wall split: active 21 min 28 s | waiting on the human 0 min 0 s | waiting on background work 3 h 0 min
  Time per tool: Bash 70× 12 min 5 s | WebSearch 11× 1 min 50 s | SendMessage 6× 0 min 41 s | Agent 7× 0 min 36 s | ToolSearch 1× 0 min 3 s | EnterWorktree 1× 0 min 0 s
       4 min 6 s  Bash: Check the last change, main, and the final frontend checks
      0 min 52 s  Bash: Fix the frontend nits, run their tests, and read the retrospective template
      0 min 44 s  Bash: Install frontend packages and check the browser and disk
      0 min 31 s  Bash: Write slice docs 51, 60, 63 and the retention reference
      0 min 30 s  Bash: Update the two text assertions and rerun the tests
```

Figures as the harness reported them; a resumed run may count its earlier context again.

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | Opus | Gates 1a and 1b | 4:05 | 225,105 | 27 |
| `gate-reviewer` | Opus | second round (resumed) | 0:44 | 243,198 | 2 |
| `backend-dev` | Sonnet | contract freeze | 8:07 | 154,252 | 23 |
| `backend-dev` | Sonnet | implementation (resumed) | 49:59 | 113,642 | 64 |
| `frontend-dev` | Sonnet | implementation | 13:59 | 144,402 | 26 |
| `code-auditor` | Opus | audit | 5:05 | 257,082 | 25 |
| `backend-dev` | Sonnet | audit fixes and test gaps (fresh) | 86:25 | 260,884 | 77 |
| `code-auditor` | Opus | second audit (resumed) | 1:39 | 358,093 | 10 |
| `backend-dev` | Sonnet | second fixes, faster tests (resumed) | 108:28 in all | 324,822 | 104 in all |
| `code-auditor` | Opus | third audit (resumed) | 2:25 | 86,342 | 9 |
| `backend-dev` | Sonnet | last lock tests (fresh) | 7:50 | 84,569 | 11 |
| `code-auditor` | Opus | CI fix (resumed) | 0:33 | 103,390 | 4 |

### Improvement

- **Rework share**: 65 % = 1,218,100 / 1,887,478 sub-agent tokens, without `gate-reviewer` (slice 53: 44 %, slice 56: 32 %).
- **Largest avoidable cost**: the audit fix run of 86 minutes. The test kit started every company of the test database again for each test (45 to 100 s per test), and the first implementation run ended with the lock mutations and five groups of tests missing. After the change of the kit the export tests take 163 s instead of 466 s.
- **Result of the last change** (a table of every path that takes or waits for a lock): keep. No deadlock was found after the design (slice 53: three). The table was wrong in two places at first (how long a PDF holds a row, who waits for the export), and the gate review could see it because there was a table.
- **One change for the next slice**: proposed, not made: "a lock test is handed over with the failure seen without its lock; without it the test counts as missing". File: `.claude/agents/backend-dev.md`. Judge it by lock tests that later prove to pass without their lock (this slice: two).

## 5. Diff Footprint

Measured before the first commit, working tree against `main`.

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 6 | +2908 / −2 |
| tests | 39 | +2890 / −12 |
| docs | 14 | +473 / −11 |
| production | 56 | +2875 / −17 |

Hand-written production files: 56 (+2875 / −17)
```
