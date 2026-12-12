# Slice 23 retrospective: Operational dashboard

- **Slice doc**: `docs/slices/23-operational-dashboard.md` (ACs AC-23.1–23.14)
- **Branch(es)**: `feat/23-operational-dashboard`
- **Delivered**: 2026-12-13 (Human Gate 2 approved, no changes requested)

## 1. Human Steering & Architectural Decisions

- **Onboarding tile counts candidates** (`Invited` up to `ReadyForActivation`) and links to `/candidates`, chosen over the employee status `OnboardingInProgress`, which since Slice 17 only holds legacy rows (Gate 1a). (recommended)
- **No "View all" on recent activity**: the prototype's link was dropped rather than adding an activity page or an in-place expansion (Gate 1a). (recommended)
- **Contracts awaiting signature = employment contracts only** (`Sent`, not lapsed); onboarding agreements in `ContractReady` stay on the candidates list (Gate 1a). (recommended)
- **Work visas: expired only**, no "expiring within 30 days" warning, as in the approved prototype (Gate 1a). (recommended)
- **`StepSaved` rows left out of recent activity** (new AC-23.14): one candidate filling in the wizard would otherwise fill the five-row feed (Gate 1b). (recommended)
- **One `overview` endpoint replaces `review-queue`, `activation-queue` and `site-headcount`**; their nine tests were deleted and their assertions re-covered in the overview tests (checked by the auditor). The server orders the tasks (overdue first) and omits zero counts, so that rule lives in one place (Gate 1b). (recommended)
- **Sidebar badges from a separate `attention-counts` endpoint**, refetched on each navigation, passed from the root route so `components/layout` imports no feature (Gate 1b). (recommended)
- **H&S outstanding counts only current document versions**: a pending row of a replaced version can no longer be acknowledged. Added to AC-23.4 during Phase 3; confirmed by the human at Gate 2. (recommended)
- **Contract description changes after the freeze**: the `activity` endpoint's XML summary was corrected twice (the limit, then the subject types), which changed only the description in `openapi.json` (hashes `d2a285de` -> `506b3b44` -> `e14f2b38`); no shape changed.

## 2. Code Auditor Findings

Verdict: passed with findings; no blocker, no red-line violation.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `frontend/e2e/dashboard.spec.ts:30` | Tile-name regex ignored the spaces Playwright puts between block children | fixed |
| should-fix | `frontend/e2e/dashboard.spec.ts:71` | Activity filter could match several rows of one candidate (strict mode) | fixed (asserts the "was approved" sentence) |
| should-fix | `RecentActivityHandler.cs`, `activity-sentences.ts` | Events without a resolvable subject named the actor as the subject; bare `"Site"` literal for a type nothing writes | fixed (contract events resolve to the employee; null subject renders "<actor>: <action>"; Site branch removed) |
| should-fix | backend tests | AC-23.12 mis-tagged; no test for H&S detail, contracts-awaiting names / `Since`, the machine-derived link-resend set or an expired `ContractSigned` link | fixed |
| nit | `Candidate.LinkLifecycle.cs:16` | Default-instance probe of the machine silently breaks if `ResendLink` gains a guard | fixed (comment + pin test) |
| nit | dashboard overview tests | Tautological assertions to silence unused variables | fixed |
| nit | `frontend/e2e/dashboard.spec.ts:55` | `toContainText('0')` vacuous on a name containing digits | fixed |
| nit | `employee-filter.ts:7` | Pass-through re-export | fixed |
| nit | three invalidation sites | Dashboard-key invalidation duplicated | not a defect: three one-line calls; extract when a fourth appears |
| nit | `attention-counts-api.ts:23` | Path in the query key leaves one cache entry per route | not a defect: about 20 routes, 5-minute gc |
| should-fix | `ComplianceTasks.cs` (performance) | Failed emails / H&S rows / site counts loaded and grouped in memory | fixed (counts and grouping in SQL, only the three oldest rows read) |
| should-fix | `ComplianceTasks.VisaExpiredAsync` (performance) | Loads full employees, decrypting every protected column to read the visa date | not a defect at this size: the date is ciphertext bound to the row and only the interceptor decrypts it; see §3 |

## 3. Drift & Tech Debt Watch

- **Visa expiry check decrypts every protected column** of each `Active` / `OffboardingInProgress` employee on every dashboard load. Revisit when the workforce grows past a few hundred or the dashboard gets slow: a plaintext, indexable expiry column is a schema and privacy decision.
- **Contracts awaiting signature** loads full `Sent` contracts to reuse `Contract.EffectiveStatus`; bounded by open contracts.
- **"Not assigned"** is computed twice: the backend (no active `EmployeeSite`) and the employees list filter `?site=none` in the browser. A change to what "assigned" means must change both.
- **Ready-to-activate `Since`** is not asserted in the backend tests (the order is, by name).
- **Root-layout query**: the admin layout now fetches `attention-counts` on every page, so a unit test counting all GET calls of an admin page counts one more. Count by path (gate 3 caught `site-form-sheet.test.tsx`; the sites tests now filter on `/api/admin/sites`).
- **Static members on persisted entities**: `FieldEncryptionBindingTests` requires every public property of `Candidate` to be a column; a derived rule set is a `static readonly` field, not a property (gate 2 caught `StatusesAllowingLinkResend`).
- **E2E link names on the dashboard**: "Sites" now appears three times on the dashboard (sidebar, site allocation header, a tile name); `auth.spec.ts` now scopes it to the `Main` navigation (gate 4).

## 4. Time & Token Usage

- **Agent time**: about 1:18 = 24 min active + 54 min waiting on background work (one Main Session, figures taken just before Gate 2).

```text
Session 8ebd7119-7299-4373-9229-cbc9a773e9d0  2026-12-12 20:20Z → 2026-12-12 21:59Z (wall 1 h 38 min)
  First prompt: <ide_selection>The user selected the lines 28 to 28 from d:\1_Projects\github\human-resource-managem
  Branches: main, feat/23-operational-dashboard
  Models: claude-opus-5-5
  Active 24 min 9 s | 63 requests | 56 tool calls | output 40,621 | fresh input 105,527 | cache read 7,162,516
  Wall split: active 24 min 9 s | waiting on the human 20 min 8 s | waiting on background work 54 min 5 s
  Time per tool: Bash 45× 14 min 46 s | AskUserQuestion 1× 2 min 28 s | SendMessage 2× 0 min 15 s | Agent 5× 0 min 0 s | Write 1× 0 min 0 s | ToolSearch 1× 0 min 0 s
      3 min 41 s  Bash: Gate 3 rerun: lint, type-check, tests, build
      3 min 36 s  Bash: Gate 3: frontend lint, type-check, tests, build
      2 min 52 s  Bash: Gate 4: browser E2E against the isolated stack
      2 min 28 s  AskUserQuestion: (no description)
      2 min 23 s  Bash: Gate 4 rerun: browser E2E
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | Sonnet | contract freeze | 2 min 38 s | 58,773 | 15 |
| `backend-dev` | Sonnet | implementation (resumed; harness figures cumulative with the freeze) | 20 min 40 s | 189,066 | 61 |
| `frontend-dev` | Sonnet | implementation | 22 min 12 s | 148,464 | 54 |
| `frontend-dev` | Sonnet | sub-line fix (resumed; cumulative tokens) | 1 min 18 s | 152,870 | 2 |
| `code-auditor` | Sonnet | audit | 3 min 23 s | 111,196 | 21 |
| `backend-dev` | Sonnet | audit fixes (fresh) | 5 min 14 s | 117,754 | 58 |
| `frontend-dev` | Sonnet | audit fixes (fresh) | 2 min 37 s | 35,315 | 11 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +451 / −322 |
| tests | 24 | +1168 / −421 |
| docs | 4 | +86 / −4 |
| production | 42 | +963 / −342 |

Hand-written production files: 42 (+963 / −342)
```
