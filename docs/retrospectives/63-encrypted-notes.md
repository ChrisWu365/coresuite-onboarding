# Slice 63 retrospective: Encrypted notes

- **Slice doc**: `docs/slices/63-encrypted-notes.md` (ACs AC-63.1–63.15)
- **Branch(es)**: `feat/63-encrypted-notes`
- **Delivered**: draft pull request 2026-12-30. Gate 2 is not passed: the coordinator asks the human before the merge.

## 1. Human Steering & Architectural Decisions

The human approved the start of the slice. All other decisions were made by the agent (autonomous mode) and none is approved by the human.

- **A second column for the encrypted value**: chosen over encrypting in the same column, because a wrong key and a plain text look the same there and a note could be encrypted twice.
- **The old column keeps its name and stays, empty**: the first design renamed it. The `gate-reviewer` showed that older code would then show ciphertext to the candidate.
- **Sorted by action, unknown means personal**: the history of the code showed a case nobody had named: `EmployeeActivated` held typed override reasons before slice 17.
- **Pay amounts in approvals are encrypted too**, although the pay rate itself is still a plain number.
- **`VACUUM (FULL, ANALYZE)` at the start-up, with a marker in the database**: chosen over a manual step. The reviewer added the planner's statistics and the missed clean-up after a crash.
- **`identity.audit_logs.note` left out**: not written by HR about workers.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `deploy/README.md` | After older code ran by mistake, answered notes come back; not written down | fixed (documented, GAP-63.3; the code cannot tell the cases apart) |
| should-fix | `docs/project/SECURITY.md` | List of encrypted fields was out of date | fixed |
| should-fix | `NoteStorageTests`, `NoteEncryptionTests` | Log checks ignored structured values, and one passed on an empty log | fixed |
| should-fix | slice doc | Measured times not written down | fixed |
| nit | `TenantSourceRules.cs` | Exception accepted any comment text | fixed |
| nit | `NoteCleanUp.cs` | Warning without a cause after a client timeout | fixed |
| nit | `NoteEncryption.cs` | Marker text twice without a pointer | fixed |
| nit | `.ai/slices/63.md`, `DependencyInjection.cs` | Lock table not exact; long comment line | fixed |

The second audit, of the fixes, passed.

## 3. Drift & Tech Debt Watch

- `candidates.review_note` stays as an empty column. Drop it when no backup from before this slice is left (about 6 months after the deploy), with a migration that refuses while a value is left.
- `identity.audit_logs.note`, `candidates.pay_rate` and `documents.original_file_name` are plain text (proposals in `.ai/slices/63.md`).
- The application role may still `UPDATE` `hr.audit_logs`, although nothing does.
- The start-up change was measured on the developer machine only, not on the small server.

## 4. Efficiency & Next Improvement

### Usage

One Main Session, measured before the commit. The time includes a lost connection.

```text
Session 3270e4a1-20d5-47dd-b71a-08291df46521  2026-12-29 23:56Z → 2026-12-30 01:38Z (wall 1 h 42 min)
  First prompt: Build slice 63 (encrypting the notes HR types), docs/slices/63-encrypted-notes.md, from Phase 1 to a
  Branches: main, feat/63-encrypted-notes
  Models: claude-opus-5-6
  Active 9 min 38 s | 28 requests | 50 tool calls | output 40,578 | fresh input 340,139 | cache read 6,322,474
  Wall split: active 9 min 38 s | waiting on the human 0 min 0 s | waiting on background work 1 h 33 min
  Time per tool: Bash 36× 4 min 12 s | SendMessage 1× 1 min 30 s | WebSearch 3× 0 min 26 s | ToolSearch 2× 0 min 4 s | Agent 3× 0 min 3 s | EnterWorktree 1× 0 min 2 s | Read 3× 0 min 0 s
      1 min 31 s  Bash: Run targeted tests after the fixes
      1 min 30 s  SendMessage: (no description)
      0 min 41 s  Bash: Fix the audit findings and build
      0 min 21 s  Bash: Apply the review to the design and criteria
       0 min 9 s  WebSearch: (no description)
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | see agent file | gates 1a and 1b | 1:50 | 108,889 | 15 |
| `backend-dev` | Sonnet | implementation | 31:50 | 292,368 | 51 |
| `code-auditor` | Opus | audit | 3:43 | 204,886 | 29 |
| `code-auditor` | Opus | second audit (resumed) | 0:10 | 216,319 | 1 |

### Improvement

- **Rework share**: 30 % = 216,319 / 713,573 sub-agent tokens, without `gate-reviewer` (slice 60: 28 %). All of it is the resumed second audit, which counts its old context again; the Main Session made the fixes itself.
- **Largest avoidable cost**: none large. The backend was one run of 292,368 tokens.
- **Result of the last change** (a slice that adds a column runs every class that names `RowSecurity`, `Database` or `BackupRestore`; tried through the brief): keep. Those classes passed in CI too; `TenantDataMigrationTests` found the new columns locally. The one CI failure was of another kind: `SampleDownloadTests` calls the start-up with its own services, which had no logging. A change of the start-up should run every test that calls `InitializeHrModuleAsync`.
- **One change for the next slice**: proposed, not made: "a slice that changes stored data searches the git history for retired values and meanings of the column, not only today's code". File: `docs/rules/reference/tests-and-briefs.md`. It found the typed override reasons here. Judge it by audit findings about old rows.

## 5. Diff Footprint

Measured before the first commit, working tree against `origin/main`.

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 3 | +2112 / −10 |
| tests | 13 | +843 / −8 |
| docs | 6 | +262 / −4 |
| production | 15 | +386 / −49 |

Hand-written production files: 15 (+386 / −49)
```
