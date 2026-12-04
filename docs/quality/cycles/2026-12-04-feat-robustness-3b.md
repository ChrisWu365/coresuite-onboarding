# Quality record: Robustness cycle 3b (`feat/robustness-3b`)

- **Date merged**: 2026-12-04
- **Plan**: robustness plan, `.ai/current-plan.md` (cycle 3b)
- **Scope**: blind-index email fingerprint (HMAC-SHA256, HKDF subkey) replacing the decrypt-every-row duplicate check; migration with a unique partial index on employees; startup backfill; employee email edits stay unique.
- **ACs**: AC-03.33 (new); AC-02.36, AC-02.37 reimplemented on the index

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. inline audit fixes, E2E, process changes) | 18 min 43 s active (wall 1 h 29 min) | output 19,893 / fresh input 29,424 / cache read 3,194,547 | 24 |
| Sub | `backend-dev` | Sonnet | implementation | 15 min 12 s | 123,773 | 43 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 1 s | 45,449 | 5 |

Main Session figures are the session total minus the cycle 3 snapshot (same transcript), taken before the merge.

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `SharedKernel/AesGcmFieldProtector.cs` (`Fingerprint`) | Length prefix written in machine byte order; stored fingerprints must not depend on the platform. | fixed by the Main Session (`BinaryPrimitives.WriteInt32LittleEndian`; same bytes on x64, no stored value changes) |
| F2 | nit | `Hr/Encryption/ProtectedField.cs` | Two blank lines before `BlindIndex`. | fixed by the Main Session |
| F3 | nit | `Hr/DependencyInjection.cs` | Backfill gets `CancellationToken.None` instead of the host stopping token. | not a defect: it runs before `app.Run`, when the host's stopping token cannot fire yet, like the other startup migrations and seeding |
| F4 | nit | `AesGcmFieldProtector.cs` | Rotating the data key invalidates every fingerprint; backfill fills only NULLs. | deferred → the cycle that introduces key rotation (noted in the plan's environment facts) |
| F5 | nit | `Hr/Candidates/CandidateConfiguration.cs` | Index comment also describes the employees index. | fixed by the Main Session |

## Diff size

From `node scripts/diff-size.mjs` on `11de948^1..11de948` (backfilled 2026-12-05).

| Category | Files | Lines + / − |
|---|---|---|
| production | 15 | +272 / −43 |
| tests | 9 | +438 / −14 |
| generated | 3 | +701 / −0 |
| docs | 10 | +277 / −22 |

Hand-written production files: 15 (over the limit of about 10; the limit was introduced at the end of robustness 4).

## Time

From `node scripts/session-usage.mjs d5d2b5ab` (backfilled 2026-12-05); the session also covers robustness 3, so the figures are for both.

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 2 h 27 min | 35 min 23 s | 1 h 6 min | 45 min 35 s |

Longest Main Session tool calls:
- 6 min 59 s: Bash: Watch the pipeline run to completion
- 4 min 1 s: Bash: Run frontend lint, type-check, test, build
- 3 min 14 s: Bash: Run frontend lint, type-check, test, build

Speed-ups for the next cycle: not assessed (backfilled).

## Changes to existing tests

- `CandidateDuplicateEmailTests` (AC-02.37): the duplicate employee email is now set by a direct entity save, because the update API refuses it (AC-03.33); assertions unchanged.
- `EmployeeTestKit.ValidUpdate()` generates a unique email per call; `EmployeesUpdateTests` / `EmployeeEncryptionTests` compare with the request's email instead of a literal.
- `FieldEncryptionBindingTests`: `email_fingerprint` excluded from the ciphertext column set, with a new assertion that it is the one extra string column.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings |
| Backend tests | 332 unit / 366 integration |
| Frontend lint, type-check, tests, build | green, 323 tests (no frontend change; `errors.email` already mapped) |
| Browser E2E | 8 / 8 on a fresh stack (proves the migration and backfill at startup) |
| Pipeline on `main` | success (run 47262366006: backend, frontend, e2e, sonar, deploy). The first background `gh run watch` exited before the run finished (cause unknown: its output was discarded); a status poll until `completed` replaced it. |

## Human decisions at the gates

- Gate 1: blind indexing confirmed as the standard pattern; an open candidate blocks an employee email change (except the employee's own source candidate); unique partial index on employees with fail-loud backfill; column stays nullable.
- Gate 2: approved together with the process changes (quality records, background pipeline watch, pipeline check first).
