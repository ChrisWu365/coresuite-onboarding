# Quality record: Slice 07 cycle 2 (`feat/resend-2-batch`)

- **Date merged**: 2026-12-06
- **Plan**: archived as `docs/plans/2026-12-06-slice-07-email-resend.md`
- **Scope**: `IEmailSender.SendBatchAsync` (Resend batch, permissive mode, per-email results by index); `HsLinkService.Prepare` / `StoreAsync` so links are stored only for accepted emails; `EmailOutboxProcessor` drains due H&S link jobs in batches of 100, one request and one transaction per batch.
- **ACs**: AC-07.7–07.9.

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole session to the hand-over (incl. cycle 1 pipeline record) | 8 min 22 s (1 h 22 min wall) | 11,523 / 61,701 / 1,726,094 | 18 |
| Sub | `backend-dev` | Sonnet | implementation (gates 1-2) | 14 min 33 s | 106,911 | 42 |
| Sub | `backend-dev` | Sonnet | fix round (resumed; gates 1-2) | 8 min 3 s | 119,967 | 12 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 0 min 46 s | 53,479 | 6 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `EmailOutboxConcurrencyTests.cs`, `EmailOutboxProcessor.cs` claim | §3 lock tests used one job and one employee; the multi-row claim (skip a held job, send the rest) and multi-employee share lock were untested. | fixed (`backend-dev`): `EmailOutboxBatchLockTests` (2 tests), mutation evidence: removing `SKIP LOCKED` / `FOR SHARE` fails each. |
| F2 | should-fix | `EmailOutboxProcessor.cs` result-count check | Branch for a sender returning the wrong number of results had no test. | fixed (`backend-dev`): `AC_07_9_A_sender_that_returns_the_wrong_number_of_results_fails_every_job_and_stores_no_link`. |
| F3 | should-fix | `EmailOutboxProcessor.ProcessDueAsync` | A tick is now unbounded (old cap 20); undocumented. | fixed (`backend-dev`): doc note on `ProcessDueAsync` and `EmailOutboxWorker`. |
| F4 | should-fix | `EmailOutboxProcessor.ProcessBatchAsync` comment | Crash-resend comment undersold the blast radius (whole batch, up to 100 duplicates). | fixed (`backend-dev`): comment reworded; duplicates carry links that were never stored. |
| F5 | nit | `EmailOutboxProcessor.cs:87` | ~170-character line. | fixed (`backend-dev`). |

## Diff size

From `node scripts/diff-size.mjs main` (working tree, before the commit).

| Category | Files | Lines + / − |
|---|---|---|
| production | 6 | +184 / −58 |
| tests | 4 | +424 / −0 |
| generated | 0 | +0 / −0 |
| docs | 4 | +7 / −3 (before the archive and rule updates) |

Hand-written production files: 6 (within the limit of about 10).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 22 min | 8 min 22 s | 44 min 1 s | 30 min 20 s |

Longest Main Session tool calls:
- 5 min 3 s Gates 1-2 (full rebuild + tests, after the fix round)
- 0 min 2 s incremental build check
- 0 min 1 s pipeline record

Speed-ups for the next cycle: None (the previous cycle's proposal, gates only after the fix round, was applied).

## Changes to existing tests

- `ApiFactory.cs` (`RecordingEmailSender`): new `SendBatchAsync`, `BatchRequests`, `BeforeSendBatch`, `ShapeBatchResults`; existing members and assertions unchanged.
- None of the existing `EmailOutbox*` or lock tests changed.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors (`--no-incremental`) |
| Backend tests | 451 / 652 |
| Frontend lint, type-check, tests, build | skipped (no frontend change) |
| Browser E2E | not run (no user-facing change) |
| Pipeline on `main` | pending |

## Human decisions at the gates

- Gate 1b (2026-12-06, with cycle 1): batch sending only for outbox H&S link emails; no idempotency keys.
- Gate 2 (2026-12-06): APPROVED, including the unbounded tick, locks held across the batch request, and whole-batch resend after a crash before commit.
