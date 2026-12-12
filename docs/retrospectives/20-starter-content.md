# Slice 20 retrospective: Starter content: email sign-off and sample templates

- **Slice doc**: `docs/slices/20-starter-content.md` (ACs AC-20.1–20.10; amends AC-08.1; GAP-20.1)
- **Branch(es)**: `feat/20-starter-content`
- **Delivered**: 2026-12-12 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Slice raised by the human**: they asked whether default contract / H&S templates were a good idea and whether the email templates met production standard (greeting in its own layout, no sign-off). Outcome: the greeting-in-a-shared-layout design (slice 08) is standard and stays; the missing sign-off and sender identity were the real gap; a live default contract or H&S document was rejected in favour of downloadable samples, because an employment agreement must meet the Employment Relations Act and H&S documents must describe the actual site (recommended)
- **Generic sign-off** `Kind regards, / The HR team`, no company-name setting: the admin edits the *Default* template (recommended)
- **Footer promises no reply**: the `EMAIL_FROM` inbox is not monitored (recommended)
- **Unedited sample guard**: create / new version refuse a `.docx` with the sample marker; contract preview allowed (recommended)
- **No data migration for existing *Default* rows**: the production VM was deleted, the next deploy starts fresh; local databases use "Reset to default" (recommended)
- **Skeleton samples only** (section headings + `[placeholder]` text + merge tags), no drafted clauses (recommended)
- **Samples generated in code** with `DocumentFormat.OpenXml` over committed binary `.docx` files: reviewable wording, one marker constant shared with the guard (recommended)
- **GAP-20.1 accepted**: the guard does not read PDF H&S uploads (no approved PDF text package; the guard prevents accidents, not attacks) (recommended)

## 2. Code Auditor Findings

Found during implementation by `backend-dev`, outside the approved plan, and confirmed by the auditor as root-cause fixes: `DocxUploadRules.MainPartProblem` refused a main part typed by the `Default` for `xml` (valid OPC, and how the Open XML SDK writes it), so the generated sample failed the upload rules; and a dangling relationship target made the SDK throw `InvalidOperationException` (a 500) in `DocxTemplate.ReadTokens`, a weakness that predates this slice. The human accepted the widened `DocxUploadRules` rule at Human Gate 2 (2026-12-12).

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `SampleDownloadTests.cs` | AC-20.9 (fresh install has no templates) had no test | fixed (fresh database through the real `InitializeHrModuleAsync`) |
| should-fix | `EmailTemplateReadTests.cs` | AC-20.1 fresh-seed coverage relied on the shared database being fresh and on test cleanup | fixed (same test asserts the seeded *Default*) |
| nit | `upload-hs-document-dialog.test.tsx` | Grew to 272 lines (limit 250) | fixed (sample tests in `upload-hs-document-dialog.sample.test.tsx`) |
| nit | `DocxTemplate.cs` | Every `InvalidOperationException` in the read paths mapped to "unreadable", hiding our own bugs | fixed (only exceptions thrown by the Open XML SDK assembly) |
| nit | `e2e/contract-templates.spec.ts` | No E2E for the H&S sample download | not a defect: `03-verification.md` §4 keeps E2E to one journey per slice; covered by unit tests |

## 3. Drift & Tech Debt Watch

- GAP-20.1: a PDF H&S upload is not checked for the sample marker. Revisit if an approved PDF text-extraction package is ever added.
- The guard matches the stem `SAMPLE ONLY:` case-sensitively; an admin who edits only that line keeps placeholder text. Accepted by design (the guard prevents an unedited upload, not a careless edit).
- `DocxTemplate`'s dangling-part mapping depends on the SDK throwing from its own assembly; an SDK upgrade that changes this makes the pinned test fail (intended).
- `hs-portal-page.test.tsx` is 260 lines (before this slice, untouched): split it when it is next changed.

## 4. Time & Token Usage

- **Agent time**: about 1:05 for this slice. The Main Session (`f96bfeaa`) also delivered slice 19; its totals below cover both slices (slice 19's retrospective measured 9 min active + 31 min background up to its Gate 2).

```text
Session f96bfeaa-fd9a-4453-99d2-297a68e25af0  2026-12-12 03:35Z → 2026-12-12 08:53Z (wall 5 h 18 min)
  Branches: main, feat/19-public-rate-limits-per-link, feat/20-starter-content
  Models: claude-opus-5-5
  Active 22 min 54 s | 80 requests | 62 tool calls | output 64,030 | fresh input 296,842 | cache read 10,344,148
  Wall split: active 22 min 54 s | waiting on the human 3 h 34 min | waiting on background work 1 h 20 min
  Time per tool: Bash 48× 10 min 54 s | SendMessage 5× 0 min 13 s | Agent 6× 0 min 0 s | Write 1× 0 min 0 s | ToolSearch 1× 0 min 0 s
      3 min 18 s  Bash: Gate 4: browser E2E against isolated stack
      3 min 16 s  Bash: Gate 3: frontend lint, type-check, tests, build
       3 min 4 s  Bash: Gate 4: browser E2E, keeping the log
      0 min 16 s  Bash: Merge slice branch into main, push, get pipeline run
      0 min 14 s  Bash: Read PRD §9, find rate-limit code, read E2E compose overrides
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | contract freeze | 1 min 31 s | 46,088 | 13 |
| `backend-dev` | sonnet | implementation | 11 min 31 s | 142,072 | 47 |
| `frontend-dev` | sonnet | implementation | 2 min 23 s | 55,550 | 15 |
| `code-auditor` | sonnet | audit | 3 min 16 s | 72,577 | 13 |
| `backend-dev` | sonnet | fix: audit 1, 2, 4 | 2 min 56 s | 151,079 | 8 |
| `frontend-dev` | sonnet | fix: audit 3 | 0 min 53 s | 59,269 | 3 |

## 5. Diff Footprint

Measured on the working tree before the commit (`node scripts/diff-size.mjs`, working tree incl. untracked vs `main`).

```text
| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +236 / −0 |
| tests | 14 | +631 / −13 |
| docs | 3 | +47 / −2 |
| production | 20 | +309 / −6 |

Hand-written production files: 20 (+309 / −6)
```
