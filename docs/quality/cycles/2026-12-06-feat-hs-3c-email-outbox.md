# Quality record: Slice 05 cycle 3c (`feat/hs-3c-email-outbox`)

- **Date merged**: 2026-12-06
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-slice-05-...md`)
- **Scope**: full stack. Admin Email outbox API under `api/admin/email-outbox`: `GET ?status=&page=` (50 per page, newest first, total count, employee name only), `POST {id}/retry` (new `LockEmailOutboxItemAsync` `FOR UPDATE`, `Retry` through the state machine, `409` unless `Failed`, `409 email_already_pending` from the pre-check or the partial unique index, audit `HsLinkEmailRetried`), `POST retry-failed` (new `LockFailedEmailsAsync` `FOR UPDATE` in id order, newest failed job per kind and employee without a pending sibling, set-based audit insert, `{ retriedCount, skippedCount }`). Email outbox page with status filter, paging, per-row Retry and "Retry all failed". No migration.
- **ACs**: AC-05.21 (extended at Gate 1b: paging, `409 email_already_pending`), AC-05.22 (new at Gate 1b: Retry all failed, requested by the human)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. the 3b pipeline check) | 7 min 59 s (51 min 50 s wall) | 21,310 / 87,118 / 3,509,151 | 29 |
| Sub | `backend-dev` | Sonnet | backend implementation | 16 min 55 s | 129,568 | 43 |
| Sub | `frontend-dev` | Sonnet | frontend implementation | 6 min 50 s | 67,407 | 20 |
| Sub | `frontend-dev` (resumed) | Sonnet | audit fixes F1, F2, F4, F5 | 2 min 3 s | 71,446 | 2 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 34 s | 55,636 | 5 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | minor | `email-outbox-table.tsx:52` | Row buttons all named "Retry"; a screen reader cannot tell which email | fixed: `aria-label="Retry email for {employeeName}"` |
| F2 | minor | `email-outbox-page.tsx:64-77` | Partial ARIA tab pattern (no tabpanel, no arrow keys) | fixed: `<nav aria-label="Status filter">` with `aria-pressed` buttons |
| F3 | minor | `.ai/current-plan.md` cycle 6 | 20,000-job retry-all timing not found in the diff or a record | not a defect: measured by `backend-dev` in a scratch test it removed (needs an FK bypass, ~13 s); figures recorded below |
| F4 | nit | `routes/email-outbox.tsx:15` | `?page=1e21` passes validation and the server answers 400 | fixed: `page <= 1_000_000` (server maximum), test added |
| F5 | nit | `email-outbox-page.tsx:38-45` | Retry error stays visible after a tab / page change | fixed: `retry.reset()` on change, test added |

Main Session: retry-all tests carried only the class trait AC-05.21; added `[Trait("AC", "AC-05.22")]` to the five retry-all tests (`03-verification.md` §6).

## Diff size

From `node scripts/diff-size.mjs main` (working tree incl. new files, before the commit).

| Category | Files | Lines + / − |
|---|---|---|
| production | 17 | +676 / −1 |
| tests | 8 | +767 / −1 |
| generated | 3 | +822 / −0 |
| docs | 5 | +22 / −5 |

Hand-written production files: 17 (over the limit of about 10). Gate 1b sized it at "about 11" counting new files; the extra comes from small edits (DI, audit constant, outbox configuration and locks, app shell) and the frontend split into page, table, badge, dialog and API files to keep each small.

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 51 min 50 s | 7 min 59 s | 12 min 16 s | 31 min 35 s |

Longest Main Session tool calls: browser E2E 1 min 41 s, frontend gate 1 min 25 s (foreground); backend gates ran in the background during the audit fixes (integration tests 4 min 13 s).

Retry-all with 20,000 failed jobs (dev machine, `backend-dev` scratch test): 8,958 ms with EF-tracked audit rows, 6,306 ms after making the audit insert set-based (status still through `Retry`). The 2 vCPU VPS will be slower.

Speed-ups for the next cycle: run the backend gates in the background while a frontend fix round runs (done here; saved about 4 min).

## Changes to existing tests

- `frontend/src/components/layout/app-shell.test.tsx`: the nav-link assertion now also expects "Email outbox"; nothing removed.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 420 / 557 |
| Frontend lint, type-check, tests, build | 431 |
| Browser E2E | passed (10 tests, incl. new `email-outbox.spec.ts`) |
| Pipeline on `main` | success (run 47542907143: backend, frontend, e2e, sonar, deploy) |

Lock tests with mutation evidence (backend-dev): `FOR UPDATE` removed from `LockEmailOutboxItemAsync` and `LockFailedEmailsAsync` failed `Retrying_a_job_waits_for_the_row_lock_of_the_job` and `Retry_all_waits_for_the_row_lock_of_a_failed_job` (tests hold `FOR KEY SHARE`); reverted.

## Human decisions at the gates

- Gate 1b: approved offset paging (50 per page) and `409 email_already_pending`; the human added "Retry all failed" as a standard function (AC-05.22).
- Gate 2: approved.
