# Quality record: Slice 05 cycle 3a (`feat/hs-3a-email-outbox`)

- **Date merged**: 2026-12-05
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-slice-05-...md`)
- **Scope**: backend only. Email outbox (`email_outbox`, `Stateless` machine Pending / Sent / Failed with back-off 1, 5, 15, 60 min, Failed at the 5th failed attempt, Retry), `hs_links` (SHA-256 only, 7 days, upsert rotation), set-based queuing of one `HsLink` job per newly assigned employee inside assign and publish-retarget, in-process `EmailOutboxWorker` + `EmailOutboxProcessor` (one job per transaction, `FOR UPDATE SKIP LOCKED`, link issued under a savepoint), `POST /api/admin/employees/{id}/hs-link` and `.../hs-link/email`. Migration `20261205095125_AddEmailOutbox`.
- **ACs**: AC-05.11 (revised, API), AC-05.16 (new endpoints), AC-05.21 (Retry transition, domain only; API in 3b)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. the 2b pipeline check) | 12 min 15 s (1 h 20 min) | 28,019 / 93,392 / 3,561,740 | 30 |
| Sub | `backend-dev` | Sonnet | implementation | 20 min 58 s | 166,371 | 52 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 41 s | 64,770 | 8 |
| Sub | `backend-dev` (resumed) | Sonnet | fix F2 | 6 min 37 s | 171,761 | 6 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | must-fix | `HsLinkEndpointTests.cs`, `EmailOutboxProcessorTests.cs` | No test of `409 employee_not_eligible` on both link endpoints or of the sender's `employee_not_eligible` attempt failure | deferred → Slice 06: `LifecycleStatus` has only `OnboardingInProgress`, so no employee can be ineligible (same reason as decision 1 of the slice's Gate 1b) |
| F2 | should-fix | `EmailOutboxConcurrencyTests.cs:128` | The queue-wait test proved the upsert waits, not that the answer is never a job that became `Sent` | fixed (backend-dev): `Queuing_an_email_while_the_pending_job_becomes_sent_answers_with_a_new_job`; mutation (non-locking pre-select) failed it |
| F3 | should-fix | `EmailOutboxProcessor.cs:44` | The sender's employee share-lock test does not change the status while the lock is held | deferred → Slice 06 (with F1, needs an ineligible status) |
| F4 | nit | `EmailOutboxWorker.cs:20` | Other test hosts might run the worker | not a defect: every other host is `factory.WithWebHostBuilder(...)` on `ApiFactory` and inherits `EmailOutbox:WorkerEnabled=false` |
| F5 | nit | `EmailOutboxProcessor.cs:45` | An ineligible employee's job spends 5 attempts (about 81 min) before `Failed` | not a defect: the approved plan specifies "the attempt fails with `employee_not_eligible`"; the job shows on the 3b/3c outbox page |

## Diff size

From `node scripts/diff-size.mjs` (working tree vs `main`, before the commit).

| Category | Files | Lines + / − |
|---|---|---|
| production | 20 | +626 / −5 |
| tests | 10 | +920 / −5 |
| generated | 5 | +1690 / −1 |
| docs | 5 | +35 / −7 |

Hand-written production files: 20 (over the limit of about 10). Gate 1b split old cycle 3 into three, but sized 3a at "about 12"; 9 of the 20 are one- to twenty-line edits (DI, DbContext, controller, audit actions, responses, `ResultControllerBase.ToAcceptedResult`). The outbox and the links could have been two cycles; at the next Gate 1 count edited files too.

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 20 min | 12 min 15 s | 33 min 33 s | 35 min 0 s |

Longest Main Session tool calls:
- 4 min 10 s: gate 2 backend tests
- 1 min 27 s: gate 3 frontend
- 0 min 34 s: gate 1 build

Speed-ups for the next cycle: none.

## Changes to existing tests

- `HsAssignTests.cs`: the five expected `AssignHsDocumentResponse(...)` values got the new fourth argument `EmailsQueued`; no assertion removed or loosened.
- `ApiFactory.cs`: sets `EmailOutbox:WorkerEnabled=false` so the shared database is drained only by tests (`OutboxKit.DrainOutboxAsync`).

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 420 / 518 |
| Frontend lint, type-check, tests, build | 417 |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | success (run 47509250247: backend, frontend, e2e, sonar, deploy) |

Lock tests with mutation evidence (backend-dev): claim without `SKIP LOCKED`, the three employee share locks (sender, regenerate, queue-email) replaced by a fake list, upsert `DO UPDATE` -> `DO NOTHING`, non-locking pre-select in `QueueHsLinkAsync`: each failed its test.

## Human decisions at the gates

- Gate 1b: email outbox with an in-process background sender instead of sending after commit (overrides the AGENTS.md "synchronous" default); AC-05.11 revised, AC-05.21 added; an Email outbox page instead of a generic job page; pending rows of inactive documents stay acknowledgeable; old cycle 3 split into 3a / 3b / 3c. A transactional email service may be configured later through the SMTP settings only.
- Gate 2: approved, with F1 / F3 deferred to Slice 06 for the reason above.
