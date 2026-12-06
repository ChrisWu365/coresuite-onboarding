# Slice 04 retrospective: Employment contracts

- **Slice doc**: `docs/slices/04-employment-contracts.md` (ACs AC-04.1–04.19)
- **Branch(es)**: `feat/contracts-1-create`, `feat/contracts-2-send`, `feat/contracts-3-signed`
- **Delivered**: 2026-12-05 (Human Gate 2 of cycle 3 approved; plan archived as `docs/plans/2026-12-05-slice-04-contracts.md` (removed in Process 6; in git history at `76cb8d1`))

Historical retrospective, written after the fact from the archived plan, the three quality records in `docs/quality/cycles/2026-12-05-feat-contracts-*.md` and entries 9–26 of `docs/interaction-log/2026-12-05.md`.

## 1. Human Steering & Architectural Decisions

- **Email abstraction**: chosen to extend the existing `IEmailSender` (SharedKernel) with an optional PDF attachment over the slice doc's new `IEmailService`, to avoid a second email port (Gate 1, recommended default).
- **Send under the row lock, synchronously**: `FOR UPDATE` on the contract, email sent while holding it (SMTP timeout 10 s), then save + commit; a failed send rolls back (502, nothing changed, AC-04.7). Outbox rejected because it needs a background worker, ruled out by the AGENTS.md "synchronous" default. Accepted residual risk: email sent but commit fails → resend duplicates it (§3). Slice 05 later reversed this default with an outbox.
- **Lazy expiry, no job**: sign-by date stored as `expires_on date` (`DateOnly`); `Expired` derived on read, persisted on the next write with a `ContractExpired` audit, then 409. Shared helper `Features/Contracts/ContractExpiry.cs` reused by send, cancel and signed upload.
- **No `xmin`** on contracts: no long-lived edit form; every action is a guarded transition under a row lock.
- **Employee eligibility**: allowed-status set (`OnboardingInProgress` only); no enum values added; AC-04.3's 409 test deferred to Slice 06 (Gate 1).
- **CA1720 on `ContractStatus.Signed` (Gate 2, cycle 1)**: the dev run renamed the domain term to `FullySigned` to satisfy the analyzer. The human asked for "industry standard solutions instead of quick-but-bad fixes"; outcome: keep `Signed` with exactly one targeted, justified `[SuppressMessage("Naming", "CA1720")]`, explicitly approved. Any other CA1720 hit is renamed or raised, never suppressed. Cost: an extra rename round (fresh `backend-dev` + `frontend-dev`, migration and OpenAPI regenerated).
- **AC-04.19 reworded (Gate 2, cycle 2)**: the AC said the loser of send + cancel gets 409, but the row lock serialises them and cancel after send is legal (AC-04.14). Tests were right; the AC text was changed ("serialised, at most one email").
- **E2E without a mail sink (Gate 1b, cycle 3)**: `SmtpEmailSender` always uses STARTTLS with certificate validation, so a sink would need a trusted cert or weakened validation. E2E covers upload → send fails with the 502 message → unsigned download; send success and signed upload are covered by integration tests (`RecordingEmailSender`) and component tests.
- **Lock held across the signed file write (Gate 1b, cycle 3)**: a concurrent cancel waits and meets `Signed` (409), so no signed PDF lands on a cancelled contract.
- **Process steering during the slice** (separate process branches, not slice code): the human had SonarCloud hotspots `S4036` on local scripts reviewed as Safe instead of non-portable code changes, which added a hotspot-review rule to `docs/rules/03-verification.md`; asked that rules live in versioned files, not agent memory ("works with the code in different machines"), which moved the E2E standing permission and the `/clear` hand-over wording into `AGENTS.md`; and led to the kick-off step, Gate 1a/1b, `scripts/watch-run.mjs` and `scripts/e2e.mjs`.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `backend/tests/CoreSuite.IntegrationTests/ContractKit.cs:69-76` | `SetStatusAsync` set `status` by raw SQL (AGENTS §6 red line) and built impossible rows (signed document copied from the unsigned one) | fixed: `ContractKit.MoveToAsync` fires the entity's own transitions with a real `SignedContracts` document |
| should-fix | `frontend/src/features/hr/contracts/upload-contract-dialog.tsx:36-37` | Upload invalidated only the contracts list; the employee's Documents section stayed stale | fixed: `employeeDetailKey` moved to `src/api/query-keys.ts` and invalidated too |
| should-fix | `Features/Contracts/CancelContract/CancelContract.cs:21-29` | A lapsed `Sent` contract (effective `Expired`) could be cancelled | deferred → cycle 2, fixed there by the shared `ContractExpiry.ExpireIfLapsedAsync` |
| should-fix | `Features/Contracts/CreateContract/CreateContract.cs:55-58` | The 409 `employee_not_eligible` path has no HTTP test; `Active` not yet allowed | deferred → Slice 06 (§3) |
| should-fix | `ContractSendConcurrencyTests.cs:43-62`, slice doc AC-04.19 | Tests (200 / 200, one email) and AC text (409 for the loser) disagreed | fixed by rewording AC-04.19 at Gate 2; tests unchanged |
| should-fix | `ApiFactory.cs:87` | `RecordingEmailSender.BeforeSend` is mutable state on the shared factory | fixed: doc comment states it is safe only because the shared collection runs serially |
| should-fix | `frontend/src/features/hr/contracts/employee-contracts.test.tsx` | 280 lines, over the 250-line limit | fixed: split into `sign-contract-row.test.tsx` and `src/test/contracts.ts` |
| nit (should have been should-fix) | `backend/tests/` (cycle 3) | No lock test for the Gate 1b lock-across-file-write decision; the audit rated it a nit and did not cite `03-verification.md` §3, which requires one | fixed: `Uploading_the_signed_pdf_waits_for_the_row_lock_of_the_contract` |
| should-fix | `ContractConcurrencyTests.Cancelling_waits_for_the_row_lock_of_the_contract` (found by the Main Session, not the auditor) | Test held `FOR NO KEY UPDATE`, which also blocks the cancel's own UPDATE, so it passed with the handler lock removed | fixed: holds `FOR KEY SHARE`; both lock tests seen failing with the lock removed; rule added to `03-verification.md` §3 |

Auditor miss worth remembering: the cycle 3 audit under-rated the missing lock test and did not catch the toothless cancel lock test; the Slice 05 plan's open items now ask the auditor to check lock-test coverage and mutation evidence for every new `Lock*Async`.

## 3. Drift & Tech Debt Watch

- **Email sent, commit fails** → employee got the email, contract stays `ReadyToSend`, a resend duplicates it. Revisit if contract send moves to the email outbox introduced in Slice 05.
- **AC-04.3 and audit F5 deferred to Slice 06**: add `Active` to `Contract.StatusesAllowingNewContract` and the HTTP 409 `employee_not_eligible` test once `OffboardingInProgress` / `Inactive` exist; `04-domain-rules.md` also requires `Stateless` for `Employee.LifecycleStatus`, not present in `Employee.cs` at the end of this slice.
- **`Draft` state unused**: kept in the enum, no MVP endpoint uses it (contracts are created in `ReadyToSend`). Revisit if contract editing before upload is requested.
- **No E2E of a successful send or the signed upload** (no mail sink, STARTTLS with cert validation). Revisit if a trusted test SMTP sink or a provider sandbox becomes available.
- **`RecordingEmailSender.BeforeSend` is shared mutable state**: safe only while the shared integration-test collection runs serially. Revisit if tests are parallelised.
- **Known flaky test** (unrelated, not fixed): `employee-form-sheet.test.tsx` "ignores Escape and the overlay until the request has finished" failed once in cycle 2, passed on re-run.
- **Cycle sizing**: cycle 1 was 29 production files and cycle 2 was 15 against a limit of about 10; the overrun came from wiring the plan did not count (SharedKernel `ErrorKind.BadGateway`, DI, controller routes, helper moves). Count edited files at Gate 1, not only new ones.

## 4. Time & Token Usage

Historical: aggregated from `docs/quality/README.md` (index rows) and the three cycle records. No per-slice `session-usage.mjs` output exists. Main Session tokens are output / fresh input / cache read. Cycles 1 and 3 shared their Main Session with process work (quality 1 pipeline fix; process cycle 2 Sonar fix), so their Main figures are not slice-only.

| Cycle | Branch | Sub-agent tokens | Main tokens (out / in / cache) | Main active / wall | Fix rounds |
|---|---|---|---|---|---|
| 1 | `feat/contracts-1-create` | 651,379 | 39,837 / 329,464 / 6,708,500 | 19 min 38 s / 5 h 20 min (4 h 28 min waiting on the human) | 1 (+1 Gate 2 rename round) |
| 2 | `feat/contracts-2-send` | 184,648 | 9,280 / 54,387 / 1,528,198 | 5 min 42 s / 20 min 46 s (to Gate 2) | 0 |
| 3 | `feat/contracts-3-signed` | 174,782 | 41,749 / 194,519 / 8,229,656 | 23 min 15 s / about 1 h 50 min | 0 |
| **Total** | | **1,010,809** | not summed (shared sessions) | 48 min 35 s active / walls not comparable | 1 (+1) |

Sub-agent runs (all Sonnet): cycle 1 `backend-dev` 148,523 (12 min 39 s), `frontend-dev` 79,014, `code-auditor` 77,400, fix rounds 155,971 + 81,993, Gate 2 rename 25,294 + 83,184; cycle 2 `backend-dev` 92,724, `frontend-dev` 46,330, `code-auditor` 45,594; cycle 3 `backend-dev` 69,607, `frontend-dev` 56,187, `code-auditor` 48,988.

## 5. Diff Footprint

Historical: from the "Diff size" tables of the cycle records (`scripts/diff-size.mjs`, working tree vs `main` before each commit).

| Cycle | Prod files (+ / −) | Test files (+ / −) | Generated (+) | Tests at end (unit / integration / frontend / E2E) | Pipeline |
|---|---|---|---|---|---|
| 1 | 29 (+975 / −35) | 11 (+1350 / −0) | 5 (+1659) | 379 / 418 / 354 / 8 | success (47440018902) |
| 2 | 15 (+319 / −23) | 8 (+558 / −4) | 2 (+316) | 383 / 434 / 361 / 8 | success (47457925784) |
| 3 | 8 (+220 / −3) | 9 (+509 / −22) | 2 (+255) | 388 / 446 / 367 / 9 | success (47479450731) |
| **Total** | **52 (+1514 / −61)** | **28 (+2417 / −26)** | **9 (+2230)** | 388 / 446 / 367 / 9 | 3 / 3 green |
