# Slice 54 retrospective: Spreadsheet import

- **Slice doc**: `docs/slices/54-spreadsheet-import.md` (AC-54.*)
- **Branch(es)**: `feat/54-spreadsheet-import` (#13)
- **Delivered**: 2026-12-29 (autonomous mode; the human approved the merge from a summary, not a code review)

Written after the merge by the coordinator session, from the state file, the audit reports and the transcripts.

## 1. Human Steering & Architectural Decisions

- **Human**: approved the design run and later the start of the build; the comparison and the retrospective postponed.
- **Decided by the agent**: all 21 gate decisions. An imported employee has no candidate, instead of an invented one; one wrong row stops the whole import; people already on record are skipped, never changed.
- **Visa and right-to-work dates are left out**, because HR cannot correct them in the app yet. Slice 56 adds that.
- **The import also needs `pay.read`** (added during the build, after slice 35): it chooses the address that contracts go to.
- **The older Word uploads were fixed here too**: the audit showed the same weakness, and it was a known security defect.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `WorkbookReader.cs` | A 56 KB workbook with many sheets blocked a CPU for a long time | fixed (audit 1) |
| must-fix | `OfficePackageLimits.cs`, `SheetReader.cs` | No limit on nesting: 2 KB took 33 s of CPU, 10 KB used up the memory | fixed: `OfficeXmlGuard` (audit 2) |
| must-fix | spreadsheet reader | No limit on one tag or one text: two files of 30 KB at once used up the memory | fixed (audit 2) |
| must-fix | `MergeTags.cs`, `DocxTemplate.cs` (slice 12) | Quadratic work: a 2 KB Word file took 33 to 52 s | fixed: linear (audit 3) |
| must-fix | Word limits | One file of 200 to 300 KB used up the memory | fixed: totals over all parts (audit 3) |
| should-fix | Office uploads | Several accepted files at once could still use up the memory | fixed: two at a time, then `503` (audit 4) |
| should-fix | `use-employee-import.ts` | The page left by itself when the import ended while "still running" was open | fixed |
| should-fix | `choose-file.tsx` | Choosing the corrected file under the same name did nothing in Chrome and Edge | fixed |
| should-fix | `import-rows-table.tsx` | The preview did not show the site start date | fixed |
| should-fix | `EmployeeImportTaskTests.cs` | The test passed with a wrong query | fixed |
| should-fix | rest, and all nits | See `.ai/slices/54.md`, "Audit" | fixed; the missing entry in `docs/human-notes.md` was not a defect, the notes were kept in the state file |

## 3. Drift & Tech Debt Watch

- After the first import neither the migration nor the code can go back.
- A template already stored beyond the new Word limits fails when an agreement is generated. No normal contract comes near them.
- The two-files gate is per process. Trigger: a second api process.
- An import cannot be undone in one step; people can only be offboarded.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 4:59 = active 0:50 + waiting on background work 4:09 (design 0:18, build 4:41, which includes a stop of about 0:40 at the usage limit).

```text
Session 073c3402-70cb-4e69-acf2-7436a0734320  2026-12-28 20:32Z → 2026-12-28 20:50Z (wall 17 min 48 s)
  Branches: main, feat/54-spreadsheet-import
  Models: claude-opus-5-6
  Active 14 min 2 s | 34 requests | 70 tool calls | output 73,612 | fresh input 446,024 | cache read 6,499,410
  Wall split: active 14 min 2 s | waiting on the human 0 min 0 s | waiting on background work 3 min 46 s
Session 28f595bc-6e93-48fe-8072-f952c5d40bb5  2026-12-28 22:38Z → 2026-12-29 03:19Z (wall 4 h 41 min)
  Branches: feat/54-spreadsheet-import
  Models: claude-opus-5-6
  Active 36 min 9 s | 89 requests | 87 tool calls | output 66,368 | fresh input 300,610 | cache read 18,283,649
  Wall split: active 36 min 9 s | waiting on the human 0 min 0 s | waiting on background work 4 h 5 min
```

(First prompt and time per tool left out.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `gate-reviewer` | opus | Gates 1a and 1b | 3:47 | 167,794 | 25 |
| `gate-reviewer` | opus | second round (resumed) | 0:48 | 198,118 | 5 |
| `backend-dev` | sonnet | contract freeze | 14:30 | 151,240 | 31 |
| `backend-dev` | sonnet | reader | 15:22 | 181,347 | 32 |
| `frontend-dev` | sonnet | implementation | 40:32 | 227,006 | 57 |
| `backend-dev` | sonnet | import | 41:59 | 291,697 | 55 |
| `code-auditor` | opus | audit 1 | 5:49 | 314,956 | 35 |
| `backend-dev` | sonnet | audit fixes (fresh) | 15:14 | 160,059 | 26 |
| `frontend-dev` | sonnet | audit fixes (fresh) | 16:13 | 108,812 | 21 |
| `code-auditor` | opus | audit 2 | 17:54 | 229,758 | 36 |
| `backend-dev` | sonnet | nesting and size limits | 28:04 | 169,535 | 37 |
| `frontend-dev` | sonnet | fixes (resumed) | 7:43 | 127,390 | 5 |
| `code-auditor` | opus | audit 3 | 9:52 | 180,337 | 25 |
| `backend-dev` | sonnet | Word limits | 20:23 | 134,071 | 35 |
| `code-auditor` | opus | audit 4 (resumed) | 6:15 | 228,479 | 7 |
| `backend-dev` | sonnet | two files at a time | 12:04 | 133,012 | 23 |
| `code-auditor` | opus | audit 5 (resumed) | 1:07 | 269,212 | 5 |

`git-committer` runs left out (19,000 to 38,000 tokens each).

### Improvement

- **Rework share**: 60 % = 1,740,665 / 2,906,911 sub-agent tokens, without `gate-reviewer` (slice 35: 27 %).
- **Largest avoidable cost**: hostile files were tested one kind at a time. Four of five audits found a new kind, each with its own fix run and audit. The first implementation had tests for unpacked size, many cells and nesting in some parts, but no memory limit and no case with several files at once.
- **Result of the last change** (`FieldEncryptionBindingTests` and `TenantDataMigrationTests` in the contract freeze): keep; no failure from the changed column. `frontend-dev` item 6 (browser behaviour first): one more slice; 1 defect of this kind (same file name).
- **One change for the next slice**: proposed, not made: code that reads an uploaded file gets hostile-file tests in its first run (nesting, one huge tag, one huge text, very many small elements, repeated references, several files at once), under the memory limit of the container. File: `.claude/agents/backend-dev.md`. Judge it by must-fix findings of this kind.

## 5. Diff Footprint

```text
Range: a36505c^1..a36505c

| Category | Files | Lines + / − |
|---|---|---|
| generated | 6 | +2902 / −14 |
| tests | 58 | +4336 / −11 |
| docs | 13 | +603 / −7 |
| production | 88 | +3475 / −300 |

Hand-written production files: 88 (+3475 / −300)
```
