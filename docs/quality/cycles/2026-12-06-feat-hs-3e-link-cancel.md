# Quality record: Slice 05 cycle 3e (`feat/hs-3e-link-cancel`)

- **Date merged**: 2026-12-06
- **Plan**: archived as `docs/plans/2026-12-06-slice-05-hs-acknowledgements.md`
- **Scope**: "Copy new link" cancels the employee's `Pending` / `Failed` H&S link emails in the same transaction (new final `Cancelled` outbox state, one audit row per cancelled job, waits for a job being sent), so a queued email can no longer replace a copied link. Email outbox page gains the `Cancelled` filter and badge; confirm dialog text updated. No migration.
- **ACs**: AC-05.23 (new), AC-05.21 (status list + filter)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. the 3d pipeline check) | 11 min 47 s (44 min 57 s wall, before the merge) | 18,052 / 79,188 / 2,600,111 | 25 |
| Sub | `backend-dev` | Sonnet | backend implementation + tests | 8 min 55 s | 93,119 | 28 |
| Sub | `frontend-dev` | Sonnet | frontend implementation + tests | 3 min 6 s | 33,274 | 7 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 32 s | 53,242 | 6 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `backend/tests/CoreSuite.IntegrationTests/EmailOutboxCancelTests.cs` `A_refused_copy_cancels_nothing` | Covers 404 / 403 but not the 409 `employee_not_eligible` path (code is correct: the 409 returns before the job lock) | deferred → Slice 06 (no ineligible lifecycle status exists yet; open item in the plan) |
| F2 | nit | AC-05.23 | No explicit 401 test for the copy endpoint | not a defect: the endpoint's 401 is covered by its existing tests and AC-05.23 adds no new auth rule |

## Diff size

| Category | Files | Lines + / − |
|---|---|---|
| production | 9 | +49 / −7 |
| tests | 6 | +310 / −4 |
| generated | 2 | +5 / −4 |
| docs | 5+ | archive, rules promotion and plan reset added in the same commit |

Hand-written production files: 9 (within the limit of about 10).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 44 min 57 s | 11 min 47 s | 21 min 17 s | 11 min 53 s |

Longest Main Session tool calls:
- 4 min 6 s: backend test suite re-run
- 1 min 39 s: browser E2E re-run
- 1 min 29 s: frontend gates re-run

Speed-ups for the next cycle: none.

## Changes to existing tests

- `hs-link-panel.test.tsx` (2 assertions): the expected confirm sentence changed from "…will replace this link when it is sent." to "Any link email still waiting to be sent is cancelled." because the behaviour changed by design; same strength (exact sentence).
- `EmailOutboxAdminKit.AddJobAsync` can now build `Cancelled` jobs (through the state machine); existing callers unchanged.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 424 / 566 |
| Frontend lint, type-check, tests, build | 461 |
| Browser E2E | passed |
| Pipeline on `main` | success (47554340446): backend, frontend, e2e, sonar, deploy |

Lock-test mutation evidence: with `FOR UPDATE` removed from `LockHsLinkJobsToCancelAsync`, both new tests in `EmailOutboxAdminConcurrencyTests` failed (`Copying_a_link_waits_for_the_row_lock_of_a_job_it_cancels`: the copy finished while the lock was held; `A_job_the_sender_marks_sent_while_the_copy_waits_is_not_cancelled`: the sent job was overwritten to `Cancelled`).

## Human decisions at the gates

- Gate 1b: approved all three defaults: the copy cancels `Pending` and `Failed` link emails; it waits for a job being sent (no 409); later assignments / publishes still queue a new link email (AC-05.11).
- Gate 2: approved.
