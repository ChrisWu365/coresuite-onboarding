# Slice 16 retrospective: H&S induction

- **Slice doc**: `docs/slices/16-hs-induction.md` (ACs AC-16.1–16.17)
- **Branch(es)**: `feat/16-hs-induction`
- **Delivered**: 2026-12-08 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **One declaration for all locked versions**: one signature and one acknowledgement PDF cover every locked H&S version, chosen over one per document because it means less signing on a phone (recommended)
- **Quiz feedback**: a failed attempt shows the score and the wrong question numbers, never the correct options; instant, unlimited retry (recommended)
- **Completion email through the outbox**: retries with back-off and admin retry, chosen over the Slice 14 synchronous send because it is the ERA copy and the last delivery chance of the signed agreement (recommended)
- **Attachments**: signed agreement, signed acknowledgement and every locked H&S PDF (recommended)
- **No locked versions**: the candidate signs the declaration only (recommended; default, not asked)
- **35 MB attachment cap** (Gate 1b): H&S PDFs that would push the email past 35 MB (Resend rejects 40 MB) are left out and the body says so in one fixed sentence; agreement and acknowledgement are always attached (recommended)
- **Gap found at design time**: `ContractSigned` had no `RegenerateLink` / `ResendLink`, so a signed candidate with an expired link could never reach step 3; added to the machine.
- **Freeze deviations** (no AC impact): document type code `HsAcknowledgements` (existing PascalCase codes); sign request members mirror `SignAgreementRequest`; per-version outcome on `LockedHsVersion`.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `Candidates/CandidateLocks.cs` (`LockCandidateForUseAsync`) | The outbox sender's new `FOR SHARE` lock had no lock test (03-verification §3) | fixed (lock test added; red with the lock removed) |
| must-fix | `Features/CandidatePortal/CandidatePortalController.cs` | 256 lines, over the 250 limit | fixed (induction actions moved to `CandidatePortalInductionController` with `[Tags("CandidatePortal")]`; `openapi.json` path order changed, generated types identical apart from order) |
| should-fix | `InductionQuizTests.cs` read-confirmation lock test | No mutation evidence | fixed (red with the lock removed) |
| should-fix | `UnitTests/CandidateTransitionTests.cs` | 254 lines | fixed (`CandidateTransitionKit.cs`) |
| should-fix | `portal-induction.test.tsx` | 350 lines | fixed (split into four specs + `test/induction-page.tsx`) |
| should-fix | `pdf-viewer.tsx`, `portal-induction-document.tsx` | The scroll gate also unlocked on a failed PDF fetch, when the candidate had seen nothing (AC-16.1) | fixed (unlocks only when the PDF loaded but cannot be rendered; a fetch failure stays locked with a retry) |
| should-fix | `RetryEmail.cs`, `RetryFailedEmails.cs` | Admin retry of a candidate job wrote no audit row | fixed (`EmailRetried` on the candidate history, labelled "Completion email retried") |
| nit | `InductionEmailTests.cs` | The ineligible-candidate test left a pending job in the shared DB | fixed (cancelled in `finally`) |
| nit | `e2e/support/induction.ts` | `completeOtherDocuments` silently depended on first-option-correct quizzes | fixed (clear failure message; coupling noted in `hs-quiz.ts`) |

## 3. Drift & Tech Debt Watch

- **Test first not followed by `backend-dev`**: it wrote the handlers before the tests, so most new tests were never seen red (they still caught two real defects, e.g. `AsNoTracking` leaving the quiz rows untracked and unsaved). Trigger: restate "show the failing run" in the next Phase 3 brief.
- **Gate 2 found two stale seed-count tests** (`DocumentStorageTests`, `MigrationDataCleanupTests`: 9 → 10 document types) that the targeted filters missed; the Main Session updated the expectations. Trigger: a freeze that seeds a lookup row → grep the tests for the old count.
- **The scroll gate is client-side only**: the server cannot prove reading; the evidence is the quiz and the signed declaration. A PDF that cannot be rendered unlocks the quiz (the download stays offered). Revisit if an auditor requires server-side read evidence.
- **E2E coupling**: leftover mandatory documents in the shared E2E DB must have first-option-correct quizzes (`fillQuiz`); the helper now fails loudly otherwise.
- **H&S records stay with the candidate** on the interim Convert (AC-16.15); Slice 17 decides what moves to the employee (otherwise the employee H&S link flow asks again).
- **The frontend fix run wrote CRLF files**; the Main Session normalised them before the commit.

## 4. Time & Token Usage

- **Agent time**: 1:34 up to Human Gate 2 = active 24 min 51 s + waiting on background work 1 h 9 min (Main Session `fed86202`); updated after the merge.

```text
Session fed86202-ce5d-4879-b820-a8b90db70c46  2026-12-08 02:40Z → 2026-12-08 04:22Z (wall 1 h 41 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/16-hs-induction
  Models: claude-opus-5-5
  Active 24 min 51 s | 49 requests | 45 tool calls | output 39,556 | fresh input 135,480 | cache read 6,153,818
  Wall split: active 24 min 51 s | waiting on the human 7 min 36 s | waiting on background work 1 h 9 min
  Time per tool: Bash 36× 18 min 40 s | AskUserQuestion 1× 5 min 56 s | SendMessage 1× 0 min 16 s | Agent 5× 0 min 1 s | ToolSearch 1× 0 min 0 s
      9 min 21 s  Bash: Gate 2: full backend test suite
      5 min 56 s  AskUserQuestion: (no description)
      3 min 48 s  Bash: Gate 3: frontend lint, types, tests, build
      3 min 10 s  Bash: Gate 4: browser E2E against the real stack
      0 min 44 s  Bash: Gate 1: zero-warning backend build
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | contract freeze | 9 min 29 s | 154,927 | 40 |
| `backend-dev` | sonnet | implementation (resumed) | 22 min 58 s | 201,371 | 55 |
| `frontend-dev` | sonnet | implementation | 18 min 43 s | 185,387 | 73 |
| `code-auditor` | sonnet | audit | 7 min 28 s | 165,646 | 31 |
| `backend-dev` | sonnet | audit fixes (fresh) | 15 min 33 s | 76,410 | 41 |
| `frontend-dev` | sonnet | audit fixes (fresh) | 5 min 20 s | 49,389 | 15 |

## 5. Diff Footprint

Working tree against `main`, before the commit.

```text
Range: main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +4016 / −223 |
| tests | 56 | +2753 / −96 |
| docs | 3 | +67 / −7 |
| production | 70 | +2235 / −345 |

Hand-written production files: 70 (+2235 / −345)
```
