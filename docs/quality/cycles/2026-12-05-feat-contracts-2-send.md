# Quality record: Slice 04 cycle 2 (`feat/contracts-2-send`)

- **Date merged**: 2026-12-05
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...`)
- **Scope**: send a `ReadyToSend` contract by email with the unsigned PDF attached, under the contract row lock (502 and no change on email failure); lazy expiry on write for send and cancel (closes audit finding F3 of cycle 1); send dialog on the employee page.
- **ACs**: AC-04.6, 04.7, 04.8, 04.15, 04.18 (send), 04.19

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (to Gate 2) | 5 min 42 s (wall 20 min 46 s) | 9,280 / 54,387 / 1,528,198 | 19 |
| Sub | `backend-dev` | Sonnet | implementation | 10 min 10 s | 92,724 | 25 |
| Sub | `frontend-dev` | Sonnet | implementation | 4 min 28 s | 46,330 | 12 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 0 min 51 s | 45,594 | 6 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `ContractSendConcurrencyTests.cs:43-62`, `docs/slices/04-employment-contracts.md:55` | AC-04.19 says the loser of send + cancel gets `409`; the row lock serialises them and cancel after send is legal (AC-04.14), so the test asserts 200 / 200 with one email. Tests and AC text disagree. | fixed (AC-04.19 reworded in the slice doc at Human Gate 2: serialised, at most one email; tests unchanged) |
| F2 | should-fix | `ApiFactory.cs:87` | `RecordingEmailSender.BeforeSend` is mutable state on the shared factory; safe only because the shared collection runs serially. | fixed (Main Session: doc comment states the constraint) |
| F3 | nit | `ContractSendConcurrencyTests.cs:44-62` | If the "cancel still blocked" assertion fires, the two request tasks are not awaited. | not a defect: the gate is released in `finally`, the tasks complete on their own, and only a failing test is affected |
| F4 | nit | `Contract.cs:~113` | `NeedsExpiry(today)` is a one-line public wrapper over private `IsLapsed`. | not a defect: it is the entity's public query for the lazy-expiry handler and keeps the expiry rule inside the entity |

## Diff size

| Category | Files | Lines + / − |
|---|---|---|
| production | 15 | +319 / −23 |
| tests | 8 | +558 / −4 |
| generated | 2 | +316 / −0 |
| docs | 2 | +2 / −2 |

Hand-written production files: 15 (over the limit of about 10). The plan estimated about 10; the overrun is wiring the plan did not count: a new `ErrorKind.BadGateway` in SharedKernel (`Error.cs`, `ResultControllerBase.cs`), the DI registration and controller route, and the shared `ContractExpiry.cs` that cancel reuses (F3 of cycle 1). Backend (11) and frontend (4) ran as separate delegations.

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 20 min 46 s (to Gate 2 gates) | 5 min 42 s | 0 min 5 s | 14 min 58 s |

Longest Main Session tool calls (top 3 from the script):
- 2 min 20 s: Gate 2 backend test suite
- 1 min 14 s: Gate 3 frontend lint, types, tests, build
- 0 min 24 s: Gate 1 zero-warning backend build

Speed-ups for the next cycle:
- Start the auditor on the backend diff while the frontend agent runs (read-only, different files); expected saving about 1 min of waiting, same audit scope since the auditor reads the final diff on a second short pass only if the frontend changed backend-facing contracts.

## Changes to existing tests

- `ApiFactory.cs`: `RecordingEmailSender` records the attachment and gains a `BeforeSend` hook; existing email assertions unchanged.
- `ContractKit.cs`: new helpers (`SendUrl`, `SendAsync`, `MoveToLapsedSentAsync` via entity transitions); no existing helper changed.
- `ErrorMappingTests.cs`: one new 502 case added; no assertion changed.
- `employee-contracts.test.tsx`: two tests added; existing ones unchanged.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 383 / 434 |
| Frontend lint, type-check, tests, build | 361 tests (`employee-form-sheet.test.tsx` "ignores Escape and the overlay..." failed once in the frontend-dev run, passed on re-run and in the Main Session run: timing-flaky, unrelated) |
| Browser E2E | 8/8 (existing journeys; no send journey yet: the full upload, send, sign, download journey is cycle 3 scope). First run was stopped by the harness for low memory and re-run in the foreground. |
| Pipeline on `main` | run 47457925784: success (backend, frontend, e2e, sonar, deploy all green, 7 min 48 s) |

## Human decisions at the gates

- Gate 2 (2026-12-05): APPROVED; AC-04.19 reworded as recommended (send and cancel are serialised by the row lock, the second request sees the status the first left, at most one email).
