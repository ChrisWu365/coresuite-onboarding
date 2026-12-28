# Slice 49 retrospective: Closing a candidate after signing

- **Slice doc**: `docs/slices/49-closing-after-signing.md` (ACs AC-46.7–46.12, AC-49.1–49.12)
- **Branch(es)**: `feat/49-closing-after-signing`
- **Delivered**: 2026-12-29 as a draft pull request (Gate 2 checked by the agent in autonomous mode, not reviewed by the human; the merge is the human's)

## 1. Human Steering & Architectural Decisions

All 14 decisions, with options and reasons, are in the slice doc under "Gate decisions". The human decided one thing: the slice no longer waits for a lawyer. The agent decided the rest.

- **Cautious wording instead of the lawyer's check**: the app records what happened and never says that an agreement ended. The check happens before the first real client.
- **Lock the email jobs before the candidate**, instead of after it with `SKIP LOCKED` only (changed by the gate review; now a rule in `docs/rules/01-backend-dotnet.md`).
- **The outcome is stored as coded columns**, not only as a sentence. The unmet condition is encrypted (corrected after gate 2).
- **`scripts/e2e.mjs` works from a git worktree**: it uses the main checkout's `.env` and stops and restarts the main checkout's stack, and only the services that ran.

## 2. Code Auditor Findings

The gate review found two defects before any code; two audits followed (the slice: 5 should-fix, 5 nits; the fixes: 1 should-fix, 3 nits). Gate 2 found one more.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| gate review | `UploadDocument.cs` | HR could overwrite the sealed signed agreement with an upload (since slice 14) | fixed: `409` (AC-49.9) |
| gate review | design | The open dialog would have turned into the other one after a refetch | fixed: the kind is chosen when it opens |
| should-fix | `Candidate.Closing.cs` | "The induction is signed" was read from the status; older rows have that status without an induction | fixed: the induction row decides |
| should-fix | tests | New Zealand day of the signature, check constraint and AC-49.6 untested | fixed, each seen failing |
| should-fix | `docs/human-notes.md` | Slice 49 was missing | fixed |
| nit | five places | A lock test that left a job behind, one download test, a test title, a summary, an internal word in a message | fixed |
| gate 2 | `CandidateConfiguration.cs`, `audit_logs` | The unmet condition was stored as plain text, in its column and in the history. The gate decision had confused "visible to HR" with "not encrypted" | fixed: encrypted, and left out of the stored history row |
| gate 2 | `TenantMigrationKit.cs` | The migration comparison did not know the new columns | fixed: the four columns are named |
| should-fix (audit 2) | docs | "Encrypted" was not the whole truth: for "another condition" the note names it | fixed in the docs, see §3 |
| nit (audit 2) | plan, `AGENTS.md`, script header | Three outdated sentences | fixed |

## 3. Drift & Tech Debt Watch

- **Notes are plain text** (`review_note`, `audit_logs.reason`), as since slice 02. A note can name a sensitive condition although the dialog asks not to. Revisit in slice 51 (export and deletion) or when a client needs encrypted notes.
- **Legal points are not checked by a lawyer** (`docs/human-notes.md`). Sections 5, 6 and 64 of the Employment Relations Act were read in search results only; the official page could not be opened.
- **Integration suite on this machine: 26 minutes** in both full runs, against about 5.5 before (2026-12-13). Free memory was 2 to 3 GB, with other projects' containers running. The cause was not measured. Revisit if CI gets slower too.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 1:59 = active 1:19 (of which about 1:00 waiting for gates in the foreground) + waiting on background work 0:40, measured before the commit.

```text
Session 2fdd08d4-0a10-4155-a226-b6a3c5b98259  2026-12-28 18:02Z → 2026-12-28 20:01Z (wall 1 h 59 min)
  Branches: main, worktree-49-closing-after-signing, feat/49-closing-after-signing
  Models: claude-opus-5-6
  Active 1 h 19 min | 49 requests | 77 tool calls | output 58,154 | fresh input 280,586 | cache read 12,006,034
  Wall split: active 1 h 19 min | waiting on the human 0 min 0 s | waiting on background work 39 min 44 s
```

(First prompt and time per tool left out.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `web-fetch` | n/a | official pages | 0:15 | 14,164 | 6 |
| `gate-reviewer` | opus | Gates 1a and 1b together | 2:51 | 168,807 | 26 |
| `backend-dev` | sonnet | contract freeze | 2:30 | 85,493 | 13 |
| `backend-dev` | sonnet | implementation (resumed) | 21:00 | 242,900 | 41 |
| `frontend-dev` | sonnet | implementation | 12:05 | 143,914 | 23 |
| `code-auditor` | opus | audit 1 | 2:57 | 224,449 | 28 |
| `backend-dev` | sonnet | audit fixes (fresh) | 7:44 | 118,479 | 21 |
| `backend-dev` | sonnet | gate 2 fixes (fresh) | 6:32 | 97,368 | 23 |
| `code-auditor` | opus | audit 2, fixes only | 1:37 | 117,867 | 17 |

Gate 1 passed. Gate 2, run 1: stopped by the harness for low memory. Run 2: 2 of 1821 integration tests failed (see §2). Run 3: all 1201 unit and 1823 integration tests passed. Gate 3: 1909 tests, lint, types and build passed. Gate 4: 51 passed on the first run, and the telemetry check passed.

### Improvement

- **Rework share**: 32 % = 333,714 / 1,030,470 sub-agent tokens, without `gate-reviewer` and `web-fetch` (slice 48: 43 %).
- **Largest avoidable cost**: the two existing tests that watch new columns were not in the targeted checks. They failed only in the full run: a fix run, a second audit and one more gate 2 run (215,235 tokens and about 35 minutes).
- **Result of the last change** (`frontend-dev` item 6, check browser behaviour first): one more slice. This slice had little code that depends on the browser; defects of this kind: 0 (slice 48: 3).
- **Gate review in one round for 1a and 1b**: 168,807 tokens against 791,834 in slice 48, and it found two real defects. Keep it that way when the criteria are mostly settled.
- **One change for the next slice**: when a slice adds a column to an existing table, `backend-dev` also runs `FieldEncryptionBindingTests` and `TenantDataMigrationTests`, already in the contract freeze. File: `.claude/agents/backend-dev.md` item 6. Judge it by gate 2 failures caused by a new column (this slice: 2).

## 5. Diff Footprint

`node scripts/diff-size.mjs main` (working tree, before this file was added):

```text
Range: main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +2239 / −12 |
| tests | 28 | +1381 / −36 |
| docs | 15 | +236 / −59 |
| production | 31 | +842 / −52 |

Hand-written production files: 31 (+842 / −52)
```
