# Slice 05 retrospective: H&S documents and versioned acknowledgements

- **Slice doc**: `docs/slices/05-hs-acknowledgements.md` (ACs AC-05.1–05.23, incl. 05.11a; 05.19–05.23 added at gates)
- **Branch(es)**: `feat/hs-1-documents`, `feat/hs-2a-assign-api`, `feat/hs-2b-assign-ui`, `feat/hs-3a-email-outbox`, `feat/hs-3b-portal-api`, `feat/hs-3c-email-outbox`, `feat/hs-3d-link-ui`, `feat/hs-3e-link-cancel`
- **Delivered**: 2026-12-06 (Human Gate 2 of cycle 3e approved; plan archived as `docs/plans/2026-12-06-slice-05-hs-acknowledgements.md` (removed in Process 6; in git history at `76cb8d1`))

Historical retrospective, written after the fact from the archived plan, the eight quality records `docs/quality/cycles/*-feat-hs-*.md`, entries 27–47 of `docs/interaction-log/2026-12-05.md` and 1–11 of `docs/interaction-log/2026-12-06.md`.

## 1. Human Steering & Architectural Decisions

- **Planned 4 cycles, delivered 8**: cycle 1 came in at 28 production files; at its Gate 2 the human approved splitting cycles 2 and 3 into backend and frontend review cycles. Cycle 3 then split again at each Gate 1b (3a outbox + links, 3b portal API, 3c outbox admin + page, 3d link UI) and 3e was added from an audit finding.
- **Eligibility by allowed-status set** (`HsAcknowledgement.AllowedStatuses()`, mirrored by one frontend constant): only `OnboardingInProgress` existed; exclusion and `403 locked` tests deferred to Slice 06 (slice Gate 1b).
- **New ACs at slice Gate 1b**: AC-05.19 (deactivate / reactivate; inactive blocks assign and publish, rows unchanged) and AC-05.20 (superseded `Pending` rows computed, not stored: hidden from the portal, `409 superseded`, shown "Superseded" to the admin). One superseded definition: `Features/HsDocuments/HsAcknowledgementRows.cs`.
- **Lock order document → employee (Gate 1b, 2a)**: H&S document `FOR UPDATE` first, then employees `FOR SHARE` in id order for both assign and publish-retarget; share locks are compatible, so no deadlock. Replaced the original employee → document order. An explicitly listed ineligible employee rejects the whole request (`409 employee_not_eligible`).
- **"Is the 500 limit ... production-grade? What if ... 501 employees?" (human, Gate 2, 2a)**: the cap applies only to explicit ids ("all" is uncapped), but the question led to a measurement at 5,000 / 20,000 employees: EF tracking took up to 6.3 s; both write paths were rewritten to set-based `INSERT … SELECT FROM unnest(...)` with rows still built by domain factories (1.7 s / 2.1 s at 20,000). Convention: keep every bulk path set-based.
- **Email outbox instead of "send after commit" (Gate 1b, 3a)**: the human asked whether jobs should be stored and sent by a scheduler, whether a job page is needed, and whether personal / enterprise mailboxes get blocked. Chosen: `email_outbox` table + in-process `BackgroundService` (5 s loop, one job per transaction, `FOR UPDATE SKIP LOCKED`, back-off 1/5/15/60 min, `Failed` at the 5th attempt), explicitly overriding the AGENTS.md "synchronous" default and reversing Slice 04's choice. Rejected: a generic "all async jobs" page (YAGNI); only an Email outbox page (AC-05.21). A transactional email service may be configured later through settings only.
- **Pending rows of inactive documents stay acknowledgeable** through the link (AC-05.19 "rows unchanged", Gate 1b 3a).
- **Portal (Gate 1b, 3b)**: content of a hidden (superseded / foreign) row is `404`; items carry the description; denial order `404` → `403 locked` → `403 expired`, revealing nothing.
- **"Add Retry all failed, it should be a standard function, isn't it?" (human, Gate 1b, 3c)**: new AC-05.22 (newest failed job per employee and kind, skip when a pending sibling exists, counts returned, one audit row each). Also offset paging (50) and `409 email_already_pending`.
- **"APPROVED WITH A" (human, Gate 2, 3d)**: for audit F1 (a queued link email silently invalidates a link the admin just copied), option A chosen: new cycle 3e where "Copy new link" cancels `Pending` and `Failed` link emails through a new final `Cancelled` state (AC-05.23), waiting for a job being sent rather than returning 409.
- **Scope deviation accepted (Gate 2, 2b)**: a "Select all listed" checkbox the dev added in the fix round, recorded as UI of AC-05.6.
- **Generated-files rule (human, between 2a and 2b)**: "should we add a rule for agents to avoid reading this kind of files": `AGENTS.md` §6 red line against reading `openapi.json` / `schema.d.ts` / `routeTree.gen.ts` / EF designer files whole; the auditor's diff excludes them (cycle 2a's diff dropped from 2,576 to 1,235 added lines).

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `frontend/src/features/hr/hs-documents/*.test.tsx` (1) | AC tags did not match the ACs they tested | fixed (retagged, tests split per AC) |
| should-fix | `HsDocumentUploadTests.cs:122` (1) | 404 publish did not assert that no file is stored | fixed |
| should-fix | `HsAssignConcurrencyTests.cs` / `HsAssignments.cs` (2a) | Publish-path employee share lock had a test but no mutation evidence | fixed (mutation run: test failed without the lock) |
| should-fix | `PublishHsVersion.cs` (2a) | Duplicate acknowledgement row on the publish path untested | fixed (new test; removing the catch fails it) |
| should-fix (recorded major) | `ListEmployeeHsAcknowledgements.cs` `OrderBy` (2b) | Titles are not unique: ordering by title, version interleaved two same-titled documents | fixed: order title, document id, version desc, id |
| should-fix | `assign-hs-document-dialog.test.tsx` (2b) | 500-cap test needed 501 clicks and a 30 s timeout (flaky on CI) | fixed: pure `exceedsLimit` tested directly; rule: no hundreds of DOM interactions in jsdom |
| should-fix | `src/test/employees.tsx` (2b) | Shared mock returned the employee detail for every URL, so the new section was silently unexercised | fixed: nested lists return `[]` |
| should-fix | `assign-hs-document-dialog.tsx:33` (2b) | All employees loaded and filtered client-side | not a defect: reuses the cached employee list; one constant holds the eligible set; large workforces use "All" (see §3) |
| must-fix | `HsLinkEndpointTests.cs`, `EmailOutboxProcessorTests.cs` (3a) | No test of `409 employee_not_eligible` on both link endpoints or of the sender's `employee_not_eligible` failure | deferred → Slice 06 (no ineligible status exists) |
| should-fix | `EmailOutboxConcurrencyTests.cs:128` (3a) | Queue-wait test proved the upsert waits, not that it never answers with a job that became `Sent` | fixed (new test, mutation failed it) |
| should-fix | `EmailOutboxProcessor.cs:44` (3a) | Sender's employee share-lock test never changes the status while the lock is held | deferred → Slice 06 |
| nit | `HsPortalReadTests.cs` (3b) | No 429 test on an H&S public route | fixed: `PublicRateLimitTests.H_and_s_link_lookups_over_the_limit_get_429`; every new public route also goes into `CandidatePortalSecurityTests`' exact route list |
| should-fix | `email-outbox-table.tsx:52`, `email-outbox-page.tsx:64-77` (3c) | Row buttons all named "Retry"; partial ARIA tab pattern | fixed: `aria-label` per row; `<nav>` with `aria-pressed` |
| should-fix | `frontend/e2e/hs-portal.spec.ts:94-111`, `hs-link-panel.tsx:34-40` (3d) | Queued link email issues a fresh link when sent, invalidating a just-copied link; E2E passed only because SMTP is unset; same race in production | test/UI fixed in 3d (`scripts/e2e.mjs` forces `SMTP_HOST=''`, confirm warns); production fixed in 3e (human option A) |
| should-fix | `hs-portal-page.test.tsx:194-202` (3d) | No test for content 404 followed by list 404 | fixed |
| should-fix | `EmailOutboxCancelTests.cs` `A_refused_copy_cancels_nothing` (3e) | 409 `employee_not_eligible` path not covered | deferred → Slice 06 |

## 3. Drift & Tech Debt Watch

- **Slice 06 test debt** (cannot be written until an ineligible lifecycle status exists): AC-05.8 exclusion tests; HTTP 409 for an explicitly listed ineligible employee (2a decision c); 409 on both `hs-link` endpoints and the sender's `employee_not_eligible` failure with the share lock held while the status flips (3a F1 / F3); `403 locked` on all three public H&S endpoints (3b); 409 path of `A_refused_copy_cancels_nothing` (3e F1). `ELIGIBLE_STATUSES` (frontend) and `AllowedStatuses()` (backend) must gain `Active` together.
- **Scale on the 2 vCPU VPS**: measured on the dev machine only: assign-all 1.7 s and publish-retarget 2.1 s at 20,000 employees; retry-all of 20,000 failed jobs 6.3 s (8.96 s before the set-based audit insert). The VPS will be slower; re-measure if a tenant approaches that size.
- **Assign dialog loads every employee client-side** (2b F3, not a defect). Revisit when a workforce makes that list slow; "All eligible" is the workaround.
- **Outbox crash window**: a crash between send and commit may resend one email (accepted: harmless duplicate link email).
- **Ineligible employee's job burns 5 attempts (about 81 min) before `Failed`** (3a F5, accepted as specified). Revisit if offboarded employees flood the outbox page.
- **E2E never sends mail**: the `coresuite-e2e` stack runs with `SMTP_HOST=''`, queued link emails fail, and `e2e/hs-portal.spec.ts` relies on that. Revisit when the email provider changes.
- **`firstName` on the portal** is the first space-separated token of `Employee.FullName` (no first-name column).
- **Cycle sizing**: 7 of 8 cycles exceeded about 10 production files (28, 15, 12 (11 real), 20, 13, 17, 14; only 3e at 9). Overruns were small wiring edits (DI, audit constants, response fields) and extractions not counted at Gate 1b; count edited files, not only new ones.
- **Known flaky test** carried from Slice 04: `employee-form-sheet.test.tsx` "ignores Escape and the overlay...".

## 4. Time & Token Usage

Historical: aggregated from `docs/quality/README.md` (index rows) and the eight cycle records. No per-slice `session-usage.mjs` output exists. Main Session tokens are output / fresh input / cache read. Cycle 2b's Main Session also covered the generated-files rule discussion; 3b's wall includes an overnight wait at Gate 2.

| Cycle | Branch | Sub-agent tokens | Main tokens (out / in / cache) | Main active / wall | Fix rounds |
|---|---|---|---|---|---|
| 1 | `feat/hs-1-documents` | 309,112 | 27,979 / 91,343 / 4,179,698 | 13 min 38 s / 1 h 3 min | 0 |
| 2a | `feat/hs-2a-assign-api` | 239,474 | 40,664 / 112,042 / 6,030,289 | 24 min 23 s / 1 h 27 min | 0 (+ re-audit of the set-based rewrite) |
| 2b | `feat/hs-2b-assign-ui` | 322,195 | 28,277 / 88,551 / 4,231,826 | 9 min 44 s / 1 h 13 min | 1 |
| 3a | `feat/hs-3a-email-outbox` | 402,902 | 28,019 / 93,392 / 3,561,740 | 12 min 15 s / 1 h 20 min | 1 |
| 3b | `feat/hs-3b-portal-api` | 161,849 | 20,790 / 175,876 / 3,914,365 | 9 min 2 s / 5 h 2 min (4 h 33 min human) | 0 |
| 3c | `feat/hs-3c-email-outbox` | 324,057 | 21,310 / 87,118 / 3,509,151 | 7 min 59 s / 51 min 50 s | 1 |
| 3d | `feat/hs-3d-link-ui` | 297,222 | 15,375 / 75,953 / 2,504,633 | 6 min 54 s / 1 h 2 min | 1 |
| 3e | `feat/hs-3e-link-cancel` | 179,635 | 18,052 / 79,188 / 2,600,111 | 11 min 47 s / 44 min 57 s | 0 |
| **Total** | | **2,236,446** | **200,466 / 803,463 / 30,531,813** | **1 h 35 min 42 s / about 12 h 44 min** | 4 |

Largest sub-agent runs (Sonnet): `backend-dev` 3a implementation 166,371 (20 min 58 s) and its resumed F2 fix 171,761 (6 tool calls, the cost of resuming a large context); `backend-dev` cycle 1 166,378 (19 min 29 s). Audits ranged 39,402–69,985 tokens.

## 5. Diff Footprint

Historical: from the "Diff size" tables of the cycle records (`scripts/diff-size.mjs`, working tree vs `main` before each commit). Cycle 2b's 12 production files include a test fixture counted as production (11 real).

| Cycle | Prod files (+ / −) | Test files (+ / −) | Generated (+ / −) | Tests at end (unit / integration / frontend / E2E) | Pipeline |
|---|---|---|---|---|---|
| 1 | 28 (+1168 / −2) | 11 (+1217 / −2) | 6 (+2231 / −0) | 401 / 465 / 396 / passed | success (47485418080) |
| 2a | 15 (+448 / −15) | 6 (+580 / −1) | 5 (+1411 / −1) | 407 / 486 / 396 / not run | success (47495492811) |
| 2b | 12 (+394 / −3) | 7 (+420 / −1) | 2 (+289 / −0) | 407 / 493 / 417 / passed | success (47501989021) |
| 3a | 20 (+626 / −5) | 10 (+920 / −5) | 5 (+1690 / −1) | 420 / 518 / 417 / not run | success (47509250247) |
| 3b | 13 (+381 / −42) | 6 (+455 / −2) | 2 (+696 / −0) | 420 / 535 / 417 / not run | success (47537174886) |
| 3c | 17 (+676 / −1) | 8 (+767 / −1) | 3 (+822 / −0) | 420 / 557 / 431 / 10 | success (47542907143) |
| 3d | 14 (+434 / −41) | 3 (+553 / −0) | 1 (+21 / −0) | 420 / 557 / 458 / 12 | success (47549091773) |
| 3e | 9 (+49 / −7) | 6 (+310 / −4) | 2 (+5 / −4) | 424 / 566 / 461 / passed | success (47554340446) |
| **Total** | **128 (+4176 / −116)** | **57 (+5222 / −16)** | **26 (+7165 / −6)** | 424 / 566 / 461 / passed | 8 / 8 green |
