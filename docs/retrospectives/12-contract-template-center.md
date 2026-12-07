# Slice 12 retrospective: Contract template center

- **Slice doc**: `docs/slices/12-contract-template-center.md` (ACs AC-12.1–12.17)
- **Branch(es)**: `feat/12-contract-template-center`
- **Delivered**: 2026-12-07 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Several named templates** (Gate 1a): chosen over one single contract template, so Slice 13's invite picks one; each has its own version history.
- **Preview a file, then publish** (Gate 1a): chosen over draft versions; preview stores nothing and writes no audit row, so no draft status or discard action exists.
- **Whole-number versions** (Gate 1a): v1, v2, ... as for H&S documents, over the spec's v1.0 / v1.1.
- **Merge-tag whitelist** (Gate 1a): the spec's 7 tags plus `agreement_date`; `start_date` commits Slice 13's invite to asking for a start date.
- **Gate 1b defaults accepted**: "latest" derived from `current_version` (no `is_latest` flag); a tag must sit inside one paragraph; preview in an in-page dialog (`<iframe>` on a blob URL; pdfjs waits for Slice 14).
- **Implementation deviations** (judged acceptable by the auditor): no `current_version_id` column (the latest row is `(template, current_version)`; a second pointer could drift); `published_by` holds the admin's email (shown in the UI), the audit row keeps the user id.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `docker-compose.yml` (gotenberg), `Features/ContractTemplates/DocxUploadRules.cs` | External relationships in a `.docx` (`TargetMode="External"`) could make LibreOffice fetch `http://api`, `postgres` or the cloud metadata address during preview | fixed: gotenberg only on an `internal: true` `converter` network shared with the api; uploads with external non-hyperlink relationships rejected (400) |
| should-fix | AC-12.17 | No test checked the Compose footprint | fixed: `scripts/compose.test.mjs` (runs in CI with the script tests) |
| nit | `frontend/.../contract-templates/docx-file.ts` | Duplicated 10 MB limit and validation shape of `validatePdf` | fixed: `validateDocx` next to `validatePdf` in `features/hr/shared/` |
| nit | `upload-template-sheet.tsx` | `zodResolver(...) as never` cast | fixed: `versionSchema = createSchema.extend(...)`, no cast |
| nit | `upload-template-sheet.tsx` | Blob URL leaked if the sheet unmounts with a preview open | fixed: unmount cleanup + test |
| nit | `ContractTemplates/DocxTemplate.cs` | Always-true `is { }` pattern | fixed |
| nit | frontend tests | AC IDs missing from test titles | fixed |
| nit | `Migrations/20261207064026_AddContractTemplates.cs` | `Down` failed when template documents exist | fixed (deletes type-9 documents first; `Down` is not exercised by a test) |
| nit | `ContractTemplatePublishTests.cs:71` | DELETE/PUT/PATCH on non-existent routes proves little for AC-12.3 | not a defect: backed by the FK test in the same file |
| nit | `published_by` varchar(100) | Long admin emails truncated | not a defect: consistent with the email-templates precedent; the audit row keeps the stable user id |

Lock mutation evidence: with `FOR UPDATE` removed from `ContractTemplateLocks`, 4 of 6 `ContractTemplateConcurrencyTests` failed (the 2 unique-index tests do not depend on the lock); restored, all pass.

## 3. Drift & Tech Debt Watch

- Footnotes, endnotes and comments are neither scanned nor merged; revisit if a template needs tags there.
- OpenXml's own DTD handling of `document.xml` is assumed (SDK default), not verified; `[Content_Types].xml` and `.rels` are parsed with hardened settings.
- The local stack restarted by `scripts/e2e.mjs` (`docker compose start`) has no `gotenberg` container until the human runs `docker compose up -d --build`; previews fail with 502 until then.
- Confirm-dialog promotion (open item) still open: Deactivate / Reactivate act without confirmation, like the H&S page.
- Slice 13 reuses `DocxTemplate` merge and `MergeTags`, and must add a start date to the invite.

## 4. Time & Token Usage

```text
Session 7cb922a9-f0ce-4630-9feb-e1eb3b6eeee0  2026-12-07 05:46Z → 2026-12-07 07:57Z (wall 2 h 11 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/12-contract-template-center
  Models: claude-opus-5-5
  Active 21 min 34 s | 34 requests | 28 tool calls | output 28,162 | fresh input 123,941 | cache read 3,796,772
  Wall split: active 21 min 34 s | waiting on the human 54 min 6 s | waiting on background work 55 min 21 s
  Time per tool: AskUserQuestion 1× 23 min 42 s | Bash 21× 10 min 59 s | Agent 4× 0 min 3 s | Read 1× 0 min 0 s | SendMessage 1× 0 min 0 s
     23 min 42 s  AskUserQuestion: (no description)
       6 min 4 s  Bash: Gate 2: backend test suite
      2 min 37 s  Bash: Gate 4: browser E2E against the real stack
       2 min 1 s  Bash: Gate 3: frontend lint, type-check, tests, build
       0 min 4 s  Bash: Create slice branch and check H&S title uniqueness
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | implementation | 27 min 47 s | 243,068 | 76 |
| `frontend-dev` | sonnet | implementation | 8 min 58 s | 90,916 | 20 |
| `code-auditor` | sonnet | audit | 5 min 59 s | 120,569 | 23 |
| `backend-dev` | sonnet | audit fixes (fresh context) | 8 min 15 s | 55,729 | 28 |
| `frontend-dev` | sonnet | audit fixes (resumed; totals cumulative) | 4 min 56 s | 110,604 | 40 |

## 5. Diff Footprint

Measured on the uncommitted working tree before the commit (`node scripts/diff-size.mjs main`, untracked files intent-added).

```text
Range: main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 6 | +3004 / −122 |
| tests | 26 | +2415 / −8 |
| docs | 2 | +46 / −3 |
| production | 45 | +1960 / −5 |

Hand-written production files: 45 (+1960 / −5)
```
