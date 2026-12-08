# Slice 15 retrospective: H&S templates and quiz

- **Slice doc**: `docs/slices/15-hs-templates-and-quiz.md` (ACs AC-15.1–15.13)
- **Branch(es)**: `feat/15-hs-templates-and-quiz`
- **Delivered**: 2026-12-08 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Quiz required only on mandatory documents** (Gate 1a): chosen over "every document" and "always optional"; only mandatory documents are locked into onboarding, so only they need a quiz for Slice 16.
- **Strictly immutable quizzes** (Gate 1a): a quiz fix is a new version, which re-targets employees for re-acknowledgement (AC-05.9); "editable until the first candidate locks it" was rejected to keep the spec's immutability rule simple and absolute.
- **Quiz-less versions stay usable** (Gate 1a): invites are never blocked; Slice 16 treats a version without a quiz as read + declaration. Blocking invites until every mandatory document had a quiz was rejected.
- **Word upload stores only the converted PDF** (Gate 1a): no original `.docx` column or file; the detail shows the source format instead.
- **Quiz as a JSON-encoded multipart field** (Gate 1b): chosen over indexed form keys (`quiz[0].options[1]`), which make the OpenAPI contract and generated client clumsy. The frontend types the JSON with the generated `HsQuizQuestionResponse` schema.
- **Convert before the transaction** (Gate 1b): no row lock is held during a converter call; the cost (a wasted conversion for a request that is then refused) was later removed by an unlocked pre-check (audit finding 2).
- **`DocxUploadRules` moved to `Features/Documents/`** (Gate 1b), shared by contract templates and H&S.
- **Contract correction in Phase 3** (Main Session): `HsSourceFormat` was frozen as a numeric enum (missing `JsonStringEnumConverter`), contrary to the design and the project convention; `frontend-dev` reported it, the backend added the converter and the contract was re-frozen (`bdc2bde6…` → `e85e35fd…`). Lesson for contract-freeze briefs: say "every new enum carries `JsonStringEnumConverter<T>`".

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | frontend dialog tests, `e2e/hs-quiz.spec.ts` | AC-15.11 covered but no test named it | fixed (titles) |
| nit | `PublishHsVersion.cs` | `.docx` converted before the 404 / 409 / `quiz_required` refusals: wasted Gotenberg work | fixed (unlocked pre-check before conversion; three tests prove the converter is not called) |
| nit | `HsUploadFile.cs` | a file named exactly `.docx` was stored as `.pdf` | fixed (`PdfName` falls back to `document.pdf`, unit test) |

Found by gate 4 (E2E), not the auditor: the upload and new-version dialogs grew past the viewport with the quiz editor and could not scroll, so **Upload** was unreachable (both `hs-portal.spec.ts` and `hs-quiz.spec.ts` timed out). Fixed with `max-h-[90dvh] overflow-y-auto` on the two dialogs. Lesson: a dialog that gains a variable-length editor needs a height limit; jsdom unit tests cannot catch it.

## 3. Drift & Tech Debt Watch

- **Slice 16**: a candidate may be locked to a mandatory H&S version without a quiz (published before this slice); the induction must skip the quiz for it (Gate 1a decision, AC-15.9). The quiz's correct answers must never reach the candidate portal (score on the server).
- The "never reaches the converter" tests were not seen failing with the pre-check removed (no mutation run); they assert the converter's received count, which would change if conversion came first.
- `hs-quiz-view.tsx` keys questions by index + text (no stable id exists, question texts are not unique); read-only list, harmless, may be flagged by SonarCloud.
- Frontend quiz rules compare options with `toLowerCase`, the backend with `OrdinalIgnoreCase`; they can differ on exotic Unicode. The server is authoritative.
- Footprint landed at 27 hand-written production files against a Gate 1b estimate of about 20 (helpers `HsQuizJson`, `hs-quiz-field`, `hs-source-file` split out to stay under 250 lines).

## 4. Time & Token Usage

```text
Session 9c5bf5ba-f0ec-478a-ac65-aa912f148e4a  2026-12-07 23:54Z → 2026-12-08 02:05Z (wall 2 h 10 min)
  First prompt: Read .ai/current-plan.md and execute the current cycle
  Branches: main, feat/15-hs-templates-and-quiz
  Models: claude-opus-5-5
  Active 27 min 45 s | 49 requests | 38 tool calls | output 30,437 | fresh input 131,559 | cache read 6,113,297
  Wall split: active 27 min 45 s | waiting on the human 1 h 12 min | waiting on background work 30 min 46 s
  Time per tool: AskUserQuestion 1× 51 min 32 s | Bash 26× 21 min 59 s | SendMessage 6× 0 min 13 s | Agent 3× 0 min 0 s | Read 1× 0 min 0 s
     51 min 32 s  AskUserQuestion: (no description)
       8 min 9 s  Bash: Gate 2: full backend test suite
       4 min 7 s  Bash: Gate 4: browser E2E against isolated stack
      3 min 25 s  Bash: Gate 3: frontend lint, type-check, tests, build
      3 min 10 s  Bash: Re-run gate 3 frontend checks
```

Tokens are cumulative per agent as the harness reported them at each hand-back.

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | contract freeze | 4 min 31 s | 74,641 | 27 |
| `backend-dev` | sonnet | implementation | 16 min 0 s | 175,005 | 73 |
| `backend-dev` | sonnet | enum contract fix | 2 min 33 s | 177,721 | 3 |
| `backend-dev` | sonnet | audit fixes | 5 min 33 s | 183,240 | 3 |
| `frontend-dev` | sonnet | implementation | 11 min 29 s | 100,949 | 34 |
| `frontend-dev` | sonnet | string enum + stable ids | 3 min 18 s | 109,036 | 4 |
| `frontend-dev` | sonnet | audit fix (AC titles) | 0 min 58 s | 110,834 | 2 |
| `frontend-dev` | sonnet | E2E fix (dialog overflow) | 1 min 41 s | 113,553 | 2 |
| `code-auditor` | sonnet | audit | 1 min 26 s | 83,243 | 12 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +1644 / −1 |
| tests | 21 | +1251 / −31 |
| docs | 2 | +31 / −3 |
| production | 27 | +978 / −249 |

Hand-written production files: 27 (+978 / −249)
```
