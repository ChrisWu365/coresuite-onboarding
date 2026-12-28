# Slice 45 retrospective: Separate workspaces

- **Slice doc**: `docs/slices/45-separate-workspaces.md` (ACs AC-45.1–45.22)
- **Branch(es)**: `feat/45-separate-workspaces`
- **Delivered**: 2026-12-28 (Human Gate 2 approved, with the improvement change)

## 1. Human Steering & Architectural Decisions

- **Three areas with their own URLs, layouts and guards** (`/app`, `/platform`, `/onboard` and `/hs`): the human's request after the UX audit. It replaces "routes kept" in PRD §11. Slice 45 goes before the candidate fixes, so later slices do not build on moving URLs. (recommended)
- **The platform switcher lists only companies the user is a member of**: chosen over the first wording of the request, "jump into a tenant's view", because AC-34.2 and PRD §14 deny the operator HR data. (recommended)
- **The console starts with Companies only**: chosen over menu items for subscriptions, platform users and system logs, which have no API. (recommended)
- **`/hs` stays apart from `/onboard`**: employees use it too. (recommended)
- **The company is not part of the URL; everyone lands on `/app`; old addresses redirect without an end date** (Gate 1a). (recommended)
- **"Back to <company>" link and the "Open Platform Admin" button on the pages without a usable company**: added at Gate 1b. (recommended)
- **Closing a signed candidate** (slice 46): the human asked whether withdrawing is legal in New Zealand. The first recommendation, one "Withdraw" with a reason, was too loose. It became three recorded outcomes and a lawyer's check before the design.

## 2. Code Auditor Findings

First audit: 1 must-fix, 3 should-fix, 5 nits. Second audit, of the fixes only: 1 should-fix, 3 nits.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `console-sidebar.tsx`, `company-page.tsx` | "Back to" became a client-side link, but `me` never goes stale: after reactivating, re-dating or renaming their own company the administrator still met the old state | fixed: the console invalidates `me`, and a gate that mounts over an invalidated `me` waits for the new answer |
| should-fix | `area-access.test.ts` | A page added outside the areas would have no guard, and no test would fail | fixed: exact list of the routes outside the areas |
| should-fix | `platform-admin-link.test.tsx` | AC-45.12 untested on the "no longer have access" page | fixed |
| should-fix | `docs/rules/02-frontend-react.md`, `tenant-gate.tsx` | Rule and comment said the company is chosen once per page load; it is once per mount | fixed |
| should-fix | `own-company.test.tsx` | The gate's failed read had no test, so a later change could leave it loading for ever | fixed; the test fails when the behaviour is removed |
| nit | several | Outdated comments; a duplicated constant; "Sign in again" with old filters; `/platform/<id>/<x>` outside the console; visible text and accessible name differ | fixed |
| nit | `CandidateLinkResendTests.cs` | 275 lines | not a defect of this slice: 274 on `main` |

## 3. Drift & Tech Debt Watch

- **Client-side moves between areas keep the query cache.** Only `heldCompany` in `tenant-gate.tsx` stops one company's data from showing under another. Revisit it when query keys change or another area gets a way into `/app`.
- **`me` cannot be read after a change in the console**: the workspace opens on the last known answer. The API still refuses, and the blocked page follows. Revisit if a user reports it.
- **Tests first**: the two `rememberedTenant` tests and the coverage-only tests from the audit were never seen failing. The approval-email assertion (AC-45.21) was not reached in the red run, because its set-up failed first.
- **Menu labels**: "Contracts" still opens "Contract templates", and the groups still follow record types: slice 47.
- **`docs/screenshots/`** shows the old sidebar. Retake after slice 47, which changes the menu again.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 2:27 = 17 min active + 2 h 10 min waiting on background work (one Main Session, measured before Gate 2). The session also holds the UX audit and the planning of slices 45-48.

```text
Session 912ce51e-6860-4630-9685-46255bbb153e  2026-12-27 21:02Z → 2026-12-28 01:45Z (wall 4 h 42 min)
  Branches: main, feat/45-separate-workspaces
  Models: claude-opus-5-6
  Active 16 min 56 s | 67 requests | 130 tool calls | output 92,669 | fresh input 737,927 | cache read 14,946,620
  Wall split: active 16 min 56 s | waiting on the human 2 h 14 min | waiting on background work 2 h 10 min
```

(First prompt and time per tool left out.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | implementation | 3:58 | 93,393 | 16 |
| `frontend-dev` | sonnet | step 1: areas, guards, redirects | 15:07 | 176,367 | 34 |
| `frontend-dev` | sonnet | step 2: menus and console | 11:16 | 171,300 | 25 |
| `code-auditor` | per agent file | audit | 4:43 | 211,526 | 25 |
| `frontend-dev` | sonnet | audit fixes (step 2 resumed) | 8:25 | 212,564 | 13 |
| `code-auditor` | per agent file | audit of the fixes | 2:03 | 130,258 | 15 |

### Improvement

- **Rework share**: 34 % = (212,564 + 130,258) / 995,408 sub-agent tokens (slice 44: 47 %).
- **Largest avoidable cost**: the resumed fix run, 212,564 tokens for 13 tool calls, mostly its carried context. The same pattern as in slice 44 (144,033 tokens for 6 tool calls). The rule asks for a fresh agent only after more than 50 tool calls, which neither run reached.
- **Result of the last change**: listing the Sonar vulnerabilities of Terraform or `PATH` code at Gate 2: one more slice, because this slice has no such code. `git-committer` copies trailers verbatim: keep, slice 44's commits carry the trailer.
- **One change for the next slice**: spawn a fresh `frontend-dev` or `backend-dev` for audit fixes when the earlier run used more than 100,000 tokens (instead of 50 tool calls) and the fixes touch more than three files. File: `AGENTS.md` §7 step 4. It removes no gate, audit or test. Judge it by the tokens of the next fix run.

## 5. Diff Footprint

`node scripts/diff-size.mjs` (working tree against `main`, before this file was added; the untracked `backend/tests/TestResults`, which is not part of the slice, is counted under tests):

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 1 | +471 / −280 |
| tests | 147 | +2518 / −718 |
| docs | 16 | +552 / −16 |
| production | 92 | +950 / −579 |

Hand-written production files: 92 (+950 / −579)
```
