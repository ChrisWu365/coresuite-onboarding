# Slice 02 retrospective: Candidate Submission, Review & Employee Conversion

- **Slice doc**: `docs/slices/02-candidate-flow.md` (ACs AC-02.1–02.34 as delivered; AC-02.35–02.39 belong to the later robustness work)
- **Branch(es)**: `feat/slice-02-cycle-1` (field encryption, `Candidate` + state machine, `AuditLog`, email sender, admin create/list/get/regenerate), `feat/slice-02-cycle-2` (cycle 1 hardening, public token portal API, document owners, file encryption, download), `feat/slice-02-cycle-3` (review transitions, admin upload, `Employee`, conversion), `feat/slice-02-cycle-4` (admin Candidates UI + E2E), `feat/slice-02-cycle-5` (public portal `/apply/$token` + full-journey E2E)
- **Delivered**: 2026-12-03 (all five cycles approved and merged the same day)

Historical retrospective, written 2026-12-06 from `docs/plans/2026-12-03-slice-02-candidate-flow.md` (removed in Process 6; in git history at `76cb8d1`) and `docs/interaction-log/2026-12-03.md` (entries 11-25). The ACs were reverse-engineered from code and tests and confirmed by the human on 2026-12-04, after delivery.

## 1. Human Steering & Architectural Decisions

- **Uploads: PDF only, one file per (candidate, document type)** (human proposal at Gate 1 "to avoid misuse of the upload function"): verified by the `%PDF-` signature, not only extension / content type; max 10 MB; re-upload replaces and deletes the old file. Trade-off noted: phone photos are not accepted.
- **Link delivery**: human required "send by email" or "copy the link and send it manually". Chosen: `sendEmail: bool` per create / regenerate, synchronous plain-text send behind `IEmailSender` (MailKit); SMTP failure never fails the operation (`emailSent: false`). Only the token's SHA-256 hash is stored; the link is shown once; "Regenerate link" invalidates the old hash.
- **Documents never mandatory** (human): submit, approve and convert work with zero documents; admin can upload for a candidate from `Submitted` until conversion.
- **Encryption of personal data** (human: "encrypted storage of sensitive personal information" and "email should be encrypted too"): AES-256-GCM per field (`email`, DOB, phone, address, three emergency fields) and, from cycle 2, uploaded files. `full_name` / `position_title` stay plain. Key from `DATA_ENCRYPTION_KEY` in the server `.env`, fail-fast when missing; losing it makes data unrecoverable (human told to back it up).
- **No blind index on email** (human asked "is Encrypted Field + Blind Index good practice"): rejected for now because no feature looked up by email server-side; list decrypts and filters client-side. Reversed later when duplicate-email rules arrived, see `00-platform-hardening.md`.
- **"Simple, Never Quick-and-Dirty" rule** (human, cycle 1 Gate 2: "I don't want Quick-and-dirty fix"): added as AGENTS.md §3 rule 4. Direct effect: the three cycle 1 audit findings were moved into cycle 2 scope instead of being accepted.
- **Context-bound encryption redesign (cycle 2)**: EF value converters cannot see the row id, so they were replaced by `FieldEncryptionInterceptor` (SaveChanges + materialization) with AAD `hr.<table>.<column>|<row id>` and `file|<storageKey>` for files. Chosen over keeping converters without AAD (ciphertext could be copied between rows). Cost: migration `AddDocumentOwners` irreversibly deletes cycle 1 candidate rows (shown to the human at Gate 2; no production candidates existed).
- **Concurrency**: `candidates` has no concurrency token; every mutating handler takes `SELECT … FOR UPDATE` (`CandidateLocks.cs`) and commits with `CancellationToken.None`. Conversion race covered by a unique index on `employees.candidate_id`.
- **Workflow rules from the human's cost review (after cycle 2: ~40 min, 99 + 39 tool calls)**: filtered tests while iterating, plan before editing, fresh sub-agent for large fix rounds, split large cycles into several delegations, auditor reads only, gates run twice not three times. Applied as a trial, committed with cycle 3.
- **Usage tracking** (human request at cycle 2 Gate 2): per-run agent usage table added to the plan; Main Session figures later backfilled with `scripts/session-usage.mjs`.
- **Model trial** (human, after cycle 3): Main Session Opus, `backend-dev` / `frontend-dev` Sonnet, `code-auditor` kept on Opus as the only independent check. Result in cycles 4-5: quality held (1 must-fix and 1 fix round each), but E2E locator bugs only surfaced against the real stack.
- **Three items accepted by the human at cycle 3 Gate 2**: `createdAt` precision nit, the extra UNIQUE index on `candidates.converted_employee_id`, `Rejected` candidates accepting admin uploads.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| not recorded | `?status=` binding (cycle 1) | Numeric / undefined enum values accepted | fixed in cycle 2 (`EnumNameModelBinder<TEnum>`) |
| not recorded | startup key check (cycle 1) | Committed development key not refused outside Development | fixed in cycle 2 (`DataEncryptionSetup.CreateProtector`) |
| not recorded | field encryption (cycle 1) | Ciphertext not bound to row / column (no AAD) | fixed in cycle 2 (interceptor redesign) |
| must-fix ×2 | cycle 2 backend (details not recorded) | Two must-fix items in the cycle 2 audit | fixed in a second `backend-dev` round (gates, not re-audited) |
| nit | `EmployeeResponse.createdAt` | 201 returns in-memory 100 ns value, can differ from later read below 1 µs | accepted by the human (cycle 3 Gate 2) |
| nit | `candidates.converted_employee_id` | UNIQUE index added beyond the plan (one-to-one model) | accepted by the human (cycle 3 Gate 2) |
| must-fix | `frontend/e2e/candidates.spec.ts` (cycle 4) | Locator by dialog name broke when the Sheet title changed | fixed (fresh `frontend-dev` round); Main Session fixed one more (`getByLabel('Email')` needed `exact: true`) |
| must-fix | `features/hr/portal/` (cycle 5) | Failed background refetch after upload replaced the filled form with the error screen | fixed |
| nit | `features/hr/portal/` (cycle 5) | 403 without `expired` / `locked` treated as locked; submit 409 showed generic text; DOB compared with local date instead of UTC | fixed |

Cycle 1 audit: PASS WITH NITS, no must-fix. Cycle 3: PASS WITH NITS, no must-fix (findings 1, 3, 4 fixed). Cycle 4: FAIL on the E2E locator only. Cycle 5: PASS WITH NITS (1 must-fix + 8 nits, all fixed).

## 3. Drift & Tech Debt Watch

- **Robustness gaps scheduled** (see `00-platform-hardening.md`, AC-02.35+): no rate limiting on public token endpoints (GAP-02.1); request-changes does not extend link expiry (GAP-02.2); no duplicate-email protection, two employees with one email possible (GAP-02.5).
- **Low gaps, deferred**: expired page silent about kept submission (GAP-02.3); rejected candidate never sees the reason, `Rejected` terminal (GAP-02.4); no cancel / withdraw for abandoned `Draft` candidates (GAP-02.6); no candidate delete, no total-size cap or malware scan (GAP-02.7); admin uploads on `Rejected` (GAP-02.8, human-accepted); approval without ID document (GAP-02.9); email best-effort, resend only by regenerate (GAP-02.10); candidate cannot view own submission (GAP-02.11); E2E covers only happy path + unknown link (GAP-02.12); duplicated submit validation with no drift test, no phone format check (GAP-02.13).
- **Orphan encrypted file** when a commit genuinely fails after storing (no dangling row). Trigger: a storage cleanup job.
- **Corrupt / moved file → `CryptographicException` → 500** on download, deliberately loud. Trigger: any user-facing download error work.
- **Audit row is not enforced**: every handler must call `AddCandidateTransition` / `AddCandidateAction`; nothing fails if one forgets. Trigger: new candidate actions.
- **Tracked entity pitfall**: encrypted plain properties refresh only on materialization; never `Reload()` a tracked candidate. New encrypted entities must be listed in `InitializedInstance` and `Seal` of `FieldEncryptionInterceptor` plus a model guard test.
- **Not exercised**: HTTP 413 (TestServer ignores `RequestSizeLimit`), lost COMMIT acknowledgement, `SmtpEmailSender` send path, OpenAPI-build branch, conversion unique-violation catch under a real race.
- **Process deviations**: cycle 1 tests written after the code; cycle 3 tests written first but never run red (did not compile).
- **Housekeeping**: a backend build on Windows rewrites `openapi.json` with CRLF only (`git checkout` it before committing).

## 4. Time & Token Usage

Historical: aggregated from the "Agent usage log" of `docs/plans/2026-12-03-slice-02-candidate-flow.md` (removed in Process 6; in git history at `76cb8d1`) (Main Session rows backfilled 2026-12-04 with `scripts/session-usage.mjs`). Cycle 1 was not recorded. Models: cycles 2-3 all `claude-fable-5-2`; cycles 4-5 Main / auditor Opus, dev agents Sonnet.

| Branch | Main tokens (output / fresh input / cache read) | Sub-agent tokens (runs) | Main active / wall | Sub-agent elapsed | Prod files / lines |
|---|---|---|---|---|---|
| `feat/slice-02-cycle-1` | not recorded | not recorded | not recorded | not recorded | not recorded |
| `feat/slice-02-cycle-2` | 26,184 / 80,085 / 2,420,509 | 759,906 (3) | 7 min 12 s / 2 h 3 min | 43 min 19 s | not recorded |
| `feat/slice-02-cycle-3` | 25,832 / 87,782 / 2,442,705 | 511,166 (4) | 8 min 57 s / 54 min | 26 min 36 s | not recorded |
| `feat/slice-02-cycle-4` | 19,653 / 166,700 / 3,914,787 | 326,040 (4) | 7 min 28 s / 2 h 14 min | 19 min 51 s | not recorded |
| `feat/slice-02-cycle-5` | 12,865 / 69,987 / 2,468,766 | 317,335 (3) | 7 min 2 s / 54 min | 12 min 55 s | not recorded |
| **Total (cycles 2-5)** | 84,534 / 404,554 / 11,246,767 | 1,914,447 (14) | 30 min 39 s / 6 h 5 min | 1 h 42 min 41 s | not recorded |

Resumed fix rounds (cycle 2: 339,601 tokens; cycle 5: 123,700) include re-read context of the first run. Test counts: start 49 unit / 46 integration / 56 Vitest / 4 E2E; end 262 unit / 238 integration / 186 Vitest / 7 E2E.

## 5. Diff Footprint

Historical: diff size was not recorded for Slice 02 (`scripts/diff-size.mjs` did not exist yet). The plan estimated cycle 4 at 20-25 files and cycle 5 at 12-18 files; the Main Session's reply to the human's cost review cites a 46-file single delegation in cycle 2 (log 2026-12-03 #17). Merge commits: `ae80b54`, `36f50a1`, `6a69ec1`, `3f0da97`, `14d15b7`.

| Branch | Prod files | Lines |
|---|---|---|
| all Slice 02 branches | not recorded | not recorded |
