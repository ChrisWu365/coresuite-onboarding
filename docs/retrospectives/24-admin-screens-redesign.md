# Slice 24 retrospective: Compliance, email and sites redesign

- **Slice doc**: `docs/slices/24-admin-screens-redesign.md` (ACs AC-24.1–24.16)
- **Branch(es)**: `feat/24-admin-screens-redesign`
- **Delivered**: 2026-12-13 (Human Gate 2 approved)

Frontend only: `openapi.json` kept its hash (`e14f2b38…`), so Phase 2 was skipped and Phase 3 was `frontend-dev` alone; gates 1-2 skipped (no `backend/` change).

## 1. Human Steering & Architectural Decisions

- **Outbox kind labels**: the prototype's kinds are made up; the real ones (`HsLink`, `OnboardingComplete`) show as "H&S link" / "Onboarding complete" (recommended)
- **Template preview on demand**: the card asks for Preview until clicked, over a live preview that would call the API per keystroke (recommended)
- **Failed-email alert on every outbox tab**, from the sidebar's cached `failedEmails` count, so no second request (recommended)
- **Quiz card with correct answers** on the H&S detail (admin only) (recommended)
- **Inactive items keep Reactivate / Activate** and hide upload, publish and assign as before; the prototypes only show active items (recommended)
- **Upload and Publish H&S as one `HsDocumentSheet`** with a mode, over two components that would drift (recommended)
- **`StatTile` as a shared `components/ui` part** (recommended). `frontend-dev` did not reuse the dashboard workforce tile: that one is a link inside one card, so the two stay separate.
- **Site detail count**: the sites feature cannot import assignments, so the route composes `ActiveAssignmentCount` (same cached query as the Assignments card) into the page, following the existing render-prop pattern.

## 2. Code Auditor Findings

No must-fix. One audit pass, all findings fixed in one fresh `frontend-dev` run.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `hs-document-sheet.test.tsx`, `hs-document-detail-page.test.tsx`, `site-detail-page.test.tsx`, `email-outbox-page.test.tsx` | Four test files over 250 lines after the slice added tests | fixed (split by describe block, tests moved unchanged) |
| should-fix | `src`, `e2e` | AC-24.10, AC-24.14 and AC-24.16 carried by no test name | fixed (older tests tagged; new `shared/admin-screens-conventions.test.ts` for AC-24.16) |
| nit | `email-outbox-retry.test.tsx` | Retry-error assertion lost its `role="alert"` check when the page gained a second alert | fixed (`closest('[role="alert"]')` restored) |
| nit | `hs-quiz-view.tsx:12-24` | List and card shared the accessible name "Quiz"; option `key` by text collides on duplicates | fixed ("Quiz questions", key by index) |
| nit | `contract-template-detail-page.tsx` | Inactive alert body repeated its title | fixed |
| nit | `sites-page.tsx:47` | Header count read as a bare number by screen readers | fixed (sr-only " sites") |

## 3. Drift & Tech Debt Watch

- `shared/admin-screens-conventions.test.ts` scans source text of five admin feature folders for raw file inputs, palette classes and hand-written status badges; it duplicates part of the ESLint rules. Revisit when slice 25 removes the portal exemption: fold it into ESLint or extend it to the portals, not both.
- The outbox page now has a permanent `role="alert"` when emails fail; tests that look for "the" alert on that page must look up by text and then check the role.
- The 390 px layout of AC-24.16 has no automated check (as in slices 21-23).

## 4. Time & Token Usage

- **Agent time**: 0:38 = active 14 min 24 s + waiting on background work 23 min 50 s (one Main Session; numbers taken before Human Gate 2).

```text
Session 883c3bd4-a74f-4b84-84ca-888c93ad7e56  2026-12-12 22:58Z → 2026-12-12 23:48Z (wall 49 min 56 s)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/24-admin-screens-redesign
  Models: claude-opus-5-5
  Active 14 min 24 s | 34 requests | 29 tool calls | output 21,533 | fresh input 112,682 | cache read 3,610,499
  Wall split: active 14 min 24 s | waiting on the human 11 min 41 s | waiting on background work 23 min 50 s
  Time per tool: Bash 25× 6 min 29 s | Agent 3× 0 min 0 s
      3 min 50 s  Bash: Run frontend gate 3
      2 min 28 s  Bash: Run browser E2E gate 4
       0 min 1 s  Bash: Check pipeline and read plan
       0 min 1 s  Bash: Read pipeline watch result
       0 min 1 s  Bash: Read slice 24 doc and design folder
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `frontend-dev` | sonnet | implementation | 20 min 3 s | 267,620 | 77 |
| `code-auditor` | sonnet | audit | 3 min 16 s | 124,334 | 30 |
| `frontend-dev` | sonnet | audit fixes (fresh) | 4 min 36 s | 53,774 | 23 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 31 | +1140 / −596 |
| docs | 2 | +37 / −3 |
| production | 35 | +668 / −495 |

Hand-written production files: 35 (+668 / −495)
```
