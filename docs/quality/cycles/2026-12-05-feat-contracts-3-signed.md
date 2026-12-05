# Quality record: Slice 04 cycle 3 (`feat/contracts-3-signed`)

- **Date merged**: 2026-12-05
- **Plan**: archived as `docs/plans/2026-12-05-slice-04-contracts.md`
- **Scope**: signed contract upload (`POST /api/admin/contracts/{id}/signed`) under the contract row lock, held across the file write, with lazy expiry first; signed-upload dialog on `Sent` rows; contracts E2E journey (upload, failing send with the 502 message, unsigned download; no mail sink, Gate 1b decision 1). Last cycle of Slice 04: plan archived, conventions promoted to `docs/rules/`.
- **ACs**: AC-04.10, 04.11, 04.13, 04.15 (signed upload 409), 04.18 (signed)

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole session (shared with the process cycle 2 Sonar fix) | 23 min 15 s active (wall about 1 h 50 min) | 41,749 / 194,519 / 8,229,656 | 66 |
| Sub | `backend-dev` | Sonnet | implementation | 12 min 4 s | 69,607 | 22 |
| Sub | `frontend-dev` | Sonnet | implementation + E2E gate | 5 min 39 s | 56,187 | 11 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 0 min 43 s | 48,988 | 7 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `frontend/src/features/hr/contracts/employee-contracts.test.tsx` | Grew to 280 lines, over the 250-line limit. | fixed (Main Session): signed-upload tests moved to `sign-contract-row.test.tsx`, shared helpers to `src/test/contracts.ts`; 219 lines. |
| F2 | nit | `.ai/current-plan.md` cycle 3 line | Still said the E2E journey signs a contract. | fixed (Main Session): wording matches Gate 1b decision 1. |
| F3 | nit | `sign-contract-dialog.tsx` | `if (!pdf) return` unreachable; `void refresh()` in `catch` could reject. | not a defect: the guard narrows `File \| undefined` for the type checker; `invalidateQueries` does not reject by default (`throwOnError` off). |
| F4 | nit | `backend/tests/` | No test for the Gate 1b lock-across-file-write decision. | fixed (Main Session): `Uploading_the_signed_pdf_waits_for_the_row_lock_of_the_contract`. It is also required by `03-verification.md` §3 (every row lock has a lock test), which the audit did not flag. |
| M1 | should-fix | `ContractConcurrencyTests.Cancelling_waits_for_the_row_lock_of_the_contract` (cycle 1) | Found by the Main Session while adding F4's test: the test held `FOR NO KEY UPDATE`, which also blocks the cancel's own UPDATE, so it passed with the handler lock removed. | fixed (Main Session): holds `FOR KEY SHARE` (conflicts only with `FOR UPDATE`); rule added to `03-verification.md` §3. |

Lock tests seen failing with the handler lock removed (handler's `LockContractByIdAsync` replaced by a plain query): the new signed-upload test and the corrected cancel test both failed ("... finished while another transaction held the contract's row lock") and pass with the lock.

## Diff size

| Category | Files | Lines + / − |
|---|---|---|
| production | 8 | +220 / −3 |
| tests | 9 | +509 / −22 |
| generated | 2 | +255 / −0 |
| docs | 7 | +26 / −9 (before the archive and record) |

Hand-written production files: 8 (within the limit of about 10).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| about 1 h 50 min (session) | 23 min 15 s | 1 h 7 min | 18 min 24 s |

Longest Main Session tool calls:
- 3 min 3 s: re-run backend build and tests
- 2 min 56 s: backend test suite
- 1 min 5 s: cancel lock test fix with mutation check

Speed-ups for the next cycle:
- Ask the auditor to check `03-verification.md` §3 lock-test coverage explicitly (and the mutation evidence) for every new `Lock*Async` call: it would have caught F4 before Gate 2, saving a post-approval backend re-run (about 3 min); same checks.

## Changes to existing tests

- `ContractConcurrencyTests.Cancelling_waits_for_the_row_lock_of_the_contract`: the competing lock changed from `FOR NO KEY UPDATE` to `FOR KEY SHARE`. This strengthens the test (it now fails without the handler lock); the assertions are unchanged.
- `employee-contracts.test.tsx`: `serve` / `open` moved to `src/test/contracts.ts` unchanged; no assertion changed.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 388 / 446 |
| Frontend lint, type-check, tests, build | 367 tests, all green |
| Browser E2E | 9/9 (`node scripts/e2e.mjs`, frontend-dev run) |
| Pipeline on `main` | merge run 47479450731: success (backend, frontend, e2e, sonar, deploy) |

## Human decisions at the gates

- Gate 1b: E2E without a mail sink (STARTTLS with certificate validation rules a sink out); row lock held across the signed file write.
- Gate 2: approved; the human marked the three `S4036` findings of the process cycle 2 scripts as accepted in SonarCloud before the merge.
