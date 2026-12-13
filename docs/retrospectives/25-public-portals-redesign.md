# Slice 25 retrospective: Public candidate and H&S portals redesign

- **Slice doc**: `docs/slices/25-public-portals-redesign.md` (ACs AC-25.1–25.15)
- **Branch(es)**: `feat/25-public-portals-redesign`
- **Delivered**: 2026-12-13 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Portal header**: chose "CoreSuite" with "Secure link", as in the prototype, over no product name, because the business name is stored nowhere and a new setting is out of scope (recommended)
- **Review step extra documents**: chose an "Add a document" button that reveals the existing type and file form over an always visible form, because most candidates add nothing and the phone screen stays short (recommended)
- **Wizard intro**: the human asked whether a separate Name next to Preferred name would be more practical. Only HR's name exists before step 1 asks for the legal name, so a second row would be empty or repeat the candidate's own entry. Kept the labelled "Preferred name" / "Job role" rows and added "Your progress is saved at every step." (recommended, after the clarification; the prototype's unlabelled name was dropped)
- **H&S link states**: kept the current wording with the new card style, because the H&S portal has no self-service resend (recommended)
- **Design**: frontend only, so no contract freeze; `PortalFrame` is composed in `routes/__root.tsx` for public paths (layouts never import features); `Button` gained an additive `lg` size; `OnboardingSummary` got a `compact` pass-through instead of a portal copy (recommended)
- **Button order (Gate 2)**: AC-25.2 ("primary above secondary") conflicted with AC-25.13 and the prototype ("Download PDF" above "I have read and acknowledge"); the human kept the read-first order and AC-25.2 now names the exceptions (AC-25.7, AC-25.13) (recommended)

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `frontend/src/features/hr/portal/signature-form.tsx:64-80` | Draw / Type `tablist` had no roving `tabIndex`, arrow keys or `tabpanel` (AC-25.15) | fixed: WAI-ARIA tabs pattern with automatic activation; failing test first |
| should-fix | `frontend/src/features/hr/hs-portal/hs-portal-page.test.tsx` | 260 lines, over the 250-line limit | fixed: blocked-link and superseded cases moved to `hs-portal-refresh.test.tsx`; shared helpers in `src/test/hs-portal.ts` |
| should-fix | portal tests | AC-25.10 and AC-25.15 not named in any test; several AC-25.3 / .4 / .8 / .9 titles carried no ID | fixed: IDs in titles (assertions unchanged), new AC-25.15 tab-list test, the 360 px E2E checks name AC-25.15 |
| nit | `frontend/src/features/hr/portal/signature-form.tsx:89` | Unformatted line | fixed |
| nit | `frontend/src/features/hr/portal/right-to-work-step.tsx:5` | Third-party import among `@/` imports | fixed |
| nit | `frontend/src/features/hr/portal/portal-intro.tsx` | AC-25.3 test titles did not name the AC | fixed |

## 3. Drift & Tech Debt Watch

- `status-badge.tsx` gained the kind `inductionDocument` (`Completed`, success) so the induction card needs no hand-written badge. Any new portal status goes through the central map.
- `portal-induction-gate.test.tsx` (AC-16.1, failed PDF download then retry) failed once under load in the fix run's targeted Vitest, then passed alone and in the full gate 3. If it fails again, find the timing cause; never raise a timeout.
- The main chunk grew to 464.6 kB (458 kB after Slice 21; Vite warns at 500 kB). The portal parts are in `_token` chunks, but `PortalFrame` sits in the root layout.
- `DownloadButton` lost its `variant` prop (always secondary, `lg`, full width): it is a portal-only part; do not reuse it on admin screens.

## 4. Time & Token Usage

- **Agent time**: 0:45 = 15 min 24 s active + 30 min 5 s waiting on background work (gates and E2E ran after this measurement and are not included).

```text
Session f3392a27-82f5-48e1-8e55-e51b20491aa5  2026-12-13 04:39Z → 2026-12-13 05:36Z (wall 56 min 30 s)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/25-public-portals-redesign
  Models: claude-opus-5-5
  Active 15 min 24 s | 33 requests | 30 tool calls | output 22,257 | fresh input 130,942 | cache read 3,689,806
  Wall split: active 15 min 24 s | waiting on the human 11 min 0 s | waiting on background work 30 min 5 s
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `frontend-dev` | sonnet | implementation | 21 min 42 s | 217,745 | 65 |
| `code-auditor` | sonnet | audit | 1 min 10 s | 64,632 | 11 |
| `frontend-dev` | sonnet | audit fixes (fresh context) | 7 min 22 s | 54,034 | 27 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 18 | +647 / −107 |
| docs | 2 | +37 / −4 |
| production | 36 | +634 / −448 |

Hand-written production files: 36 (+634 / −448)
```
