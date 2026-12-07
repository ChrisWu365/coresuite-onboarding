# Slice 11 retrospective: Magic link lifecycle

- **Slice doc**: `docs/slices/11-magic-link-lifecycle.md` (ACs AC-11.1–11.16)
- **Branch(es)**: `feat/11-magic-link-lifecycle`
- **Delivered**: 2026-12-07 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Finished candidate with an expired link** (Gate 1a): the human chose the static "already submitted" answer (`403 locked`, no resend) over a self-service resend that would reopen the summary. The draft AC-11.10 was rewritten accordingly. Revisit when slices 14 / 16 put signed-document downloads into the summary: a worker whose link expired then has no self-service way back to their copies; today they receive them by email (spec Phase 6.5).
- **Rejected candidates** (Gate 1a): a neutral `403 closed` on every portal route, with no summary and no resend.
- **Masking** (Gate 1a): IRD last 3 digits, bank last 4, health Yes/No only. The full values never reach the browser: the summary has its own response type and mapper, and the integration test asserts this on the raw JSON.
- **Email sent inside the row lock** (Gate 1b): chosen over the established "commit, then send" pattern (`RegenerateLink`), because it is the only simple way to never issue a token nobody received (AC-11.7). Cost: one candidate's row and a connection are held for the length of a Resend call. If the commit fails after the send, the emailed link does not work, but the old link still offers resend, so the case recovers by itself.
- **Separate `GET …/summary` endpoint** (Gate 1b): chosen over reshaping the form GET, so the editable form contract stays unchanged. The frontend calls it after a form `403 locked`.
- **429 responses now carry `no-store` / `nosniff`** (backend-dev, needed for AC-11.9): the rate limiter runs before MVC, so the controller-level `[NoStore]` never saw a 429. This applies to every public route.
- **New `ErrorKind.ServiceUnavailable`** → 503 ProblemDetails in SharedKernel. It is the first 503 in the API.

## 2. Code Auditor Findings

Audit passed with no must-fix or should-fix findings.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| nit | `frontend/src/features/hr/portal/portal-summary.test.tsx:56,74` | AC tags swapped (11.14 / 11.15), so the AC→test mapping was inaccurate | fixed |
| nit | `backend/tests/CoreSuite.IntegrationTests/PublicRateLimitTests.cs` (AC-11.9 test) | The 429 test did not assert `X-Content-Type-Options: nosniff`, which the handler sets | fixed |
| nit | `frontend/src/features/hr/portal/portal-locked.tsx` | After a summary `409 not_finished` (HR reopened the details meanwhile), Retry refetched only the summary and stayed stuck until a page reload | fixed: Retry invalidates `portalQueryKey(token)` and so re-reads the form; new test |
| nit | `backend/src/Modules/CoreSuite.Modules.Hr/Features/CandidatePortal/ResendLink/ResendLink.cs` | `catch (Exception)` also turns a missing template or a render bug into a generic 503 | not a defect: startup seeding guarantees the template, the warning log carries the exception type, and 503 with rollback is the correct candidate-facing answer for any send-path failure |

The auditor confirmed the lock-test mutation evidence: removing `FOR UPDATE` fails both concurrency tests. A `FOR KEY SHARE` holder would not have caught it, because rotating `token_hash` is a key update. backend-dev found this out and switched to `SendWhileRowIsLockedAsync`.

## 3. Drift & Tech Debt Watch

- **Expired path not covered by E2E**: the E2E stack cannot expire a link, and email is off there. The expired page and resend are covered by component and integration tests only. Revisit if a test-only clock or seed hook is ever added to the E2E stack.
- **Resend holds the row lock during the Resend HTTP call**: acceptable for one candidate's row. Revisit if Resend latency or timeouts ever show up in the logs, or if the resend ever moves to the outbox (which today handles employees only).
- **Summary status wording is tied to today's statuses** (`Submitted`, `PendingReview`, `Approved`). Slice 13's new status machine must remap the "finished" set (`DetailsSubmitted` onward) in `PortalAccess`, the summary handler and `portal-summary.tsx`.
- **Slice 14 / 16**: add signed-document downloads to the summary (AC-11.15 deliberately has none).

## 4. Time & Token Usage

```text
Session 505a1ab0-ae6f-4efd-9676-bccb6b7bad9d  2026-12-07 04:15Z → 2026-12-07 05:28Z (wall 1 h 12 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/11-magic-link-lifecycle
  Models: claude-opus-5-5
  Active 15 min 48 s | 29 requests | 28 tool calls | output 23,321 | fresh input 94,915 | cache read 2,780,400
  Wall split: active 15 min 48 s | waiting on the human 26 min 26 s | waiting on background work 30 min 43 s
  Time per tool: Bash 23× 24 min 22 s | AskUserQuestion 1× 6 min 9 s | Agent 3× 0 min 0 s
      9 min 52 s  Bash: Gate 4: browser E2E against the real stack
      7 min 50 s  Bash: Gate 3: frontend lint, types, tests, build
       6 min 9 s  AskUserQuestion: (no description)
      5 min 56 s  Bash: Gate 2: backend test suite
      0 min 17 s  Bash: Gate 1: backend zero-warning build
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | implementation | 23 min 29 s | 173,383 | 60 |
| `frontend-dev` | sonnet | implementation | 5 min 44 s | 79,869 | 24 |
| `code-auditor` | sonnet | audit | 2 min 16 s | 74,747 | 12 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 2 | +695 / −1 |
| tests | 19 | +1049 / −24 |
| docs | 2 | +38 / −3 |
| production | 22 | +531 / −12 |

Hand-written production files: 22 (+531 / −12)
```
