# Slice 28 retrospective: Masking personal details on admin pages

- **Slice doc**: `docs/slices/28-pii-masking.md` (ACs AC-28.1–28.9)
- **Branch(es)**: `feat/28-pii-masking`
- **Delivered**: 2026-12-15 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Display masking in the UI only**: chosen over server-side masking with an audited reveal endpoint (the root-cause option, offered first) because the human wanted it today for public screenshots, with no change to data, API or access control. The full values still reach the signed-in admin's browser (DevTools); the slice protects screens, screenshots and screen shares only. (recommended, as the option for today; the server-side option was named as the real data protection)
- **L1 / L2 / L3 display levels** (human's own rules, replacing the agent's first field list): names, emails, phones and work history stay visible; IRD, bank, DOB, address, visa expiry and signer IP are partly masked; health declarations become a completion status line. The agent's first draft had also masked email and phones; the human's rules overrode it.
- **Permanent, not demo-only**: masking by default with a reveal costs HR one click, and reverting it later would expose the data again. (recommended)
- **HR can reveal health details** with their own Show button: the follow-up alert asks the admin to check them before approving, so hiding them for good would block that work. (recommended)
- **Signer IP is L2** although it was not in the human's lists: an IP can locate a person. (recommended)
- **One Show button per card, year kept in dates**: less clutter; HR still sees age and visa timing. (recommended)
- **Supersedes part of AC-10.16**: IRD and bank account are no longer shown in full by default, only after Show.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `frontend/src/features/hr/candidates/candidate-induction-card.tsx:39` | H&S induction signer IP and user agent unmasked (AC-28.2); the design notes had named only the Signature card | fixed: shared `SignerEvidenceFields` masks both cards, own toggle, test |
| must-fix | `frontend/e2e/pii-masking.spec.ts:39` | Expected strings ignored server normalisation (IRD padded to 9 digits, bank suffix to 3); IRD passed only by substring match | fixed: normalised values, `exact: true` |
| should-fix | `frontend/src/features/hr/employees/employee-detail-layout.test.tsx:150` | Read-only assertion (no buttons, AC-17.15a) weakened to "no textbox" | fixed: every button must be a Show/Hide toggle, textbox check kept |
| should-fix | `frontend/src/features/hr/shared/reveal-toggle.tsx` | AC-28.1 and AC-28.7 had no test named with their ID | fixed: AC-28.7 remount test, AC-28.1 prefixes |
| should-fix | `frontend/src/features/hr/shared/reveal-toggle.tsx:15` | `aria-pressed` together with a changing label (contradictory announcement) | fixed: `aria-pressed` removed |
| should-fix | `frontend/src/features/hr/shared/onboarding-summary.tsx:98` | Health follow-up counting and wording duplicated with `candidate-alerts.tsx` | fixed: `followUpQuestions` / `followUpPhrase` in `onboarding-labels.ts` |
| nit | `frontend/src/features/hr/shared/onboarding-summary.tsx:98` | `healthStatusLine` exported but used only locally | fixed |
| nit | `frontend/src/features/hr/candidates/candidate-alerts.tsx:10` | Two consecutive JSDoc blocks | fixed |
| nit | `frontend/src/features/hr/candidates/candidate-detail-page.tsx:17` | Import order | fixed |

## 3. Drift & Tech Debt Watch

- **Masking is display only**: the API still returns IRD, bank, DOB, address, health details and signer IP in full to the admin. Revisit with server-side masking plus an audited reveal (a history entry per reveal) when a second admin role, an external auditor or a privacy review comes up.
- **Edit sheet and PDFs**: the employee edit sheet shows date of birth and address in full by design (AC-28.8); generated and uploaded PDFs and uploaded file names are not masked. Keep them out of public screenshots.
- **Design notes missed a card**: the H&S induction card also shows signer evidence; the audit caught it. A rule that names a kind of value ("signer IP") should be checked against every place the value is rendered (grep the field name), not only the cards named in the design.

## 4. Time & Token Usage

- **Agent time**: 0:29 = active 12 min 51 s + waiting on background work 15 min 44 s (one Main Session, until the gates; Human Gate 2 not included).

```text
Session 66cfa8d2-4173-48e8-8dc4-e381644d5bea  2026-12-14 22:52Z → 2026-12-14 23:42Z (wall 50 min 17 s)
  First prompt: <ide_opened_file>The user opened the file d:\1_Projects\github\human-resource-management\README.md i
  Branches: main, feat/28-pii-masking
  Models: claude-opus-5-5
  Active 12 min 51 s | 38 requests | 32 tool calls | output 28,413 | fresh input 99,268 | cache read 3,421,693
  Wall split: active 12 min 51 s | waiting on the human 21 min 41 s | waiting on background work 15 min 44 s
  Time per tool: Bash 25× 8 min 8 s | AskUserQuestion 1× 3 min 7 s | Edit 1× 0 min 0 s | Agent 2× 0 min 0 s | SendMessage 1× 0 min 0 s | ToolSearch 1× 0 min 0 s
      4 min 14 s  Bash: Run frontend gate 3: lint, type-check, tests, build
      3 min 41 s  Bash: Run gate 4 browser E2E against isolated stack
       3 min 7 s  AskUserQuestion: (no description)
       0 min 2 s  Bash: Check pipeline, plan status, and existing ACs about masking
       0 min 1 s  Bash: Rewrite slice 28 ACs and PRD section to the L1/L2/L3 rules
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `frontend-dev` | sonnet | implementation | 7 min 27 s | 91,148 | 24 |
| `code-auditor` | opus | audit | 2 min 12 s | 68,359 | 13 |
| `frontend-dev` | sonnet | audit fixes (resumed) | 6 min 11 s | 113,779 | 13 |

## 5. Diff Footprint

Measured on the uncommitted working tree against `main` (new files marked intent-to-add), before the commit.

```text
Range: main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 15 | +309 / −23 |
| docs | 3 | +52 / −0 |
| production | 12 | +239 / −85 |

Hand-written production files: 12 (+239 / −85)
```
