# Slice 07 retrospective: Email delivery through Resend

- **Slice doc**: `docs/slices/07-email-resend.md` (ACs AC-07.1–07.9, CONFIRMED 2026-12-06)
- **Branch(es)**: `feat/resend-1-email`, `feat/resend-2-batch`
- **Delivered**: 2026-12-06 (Human Gate 2 of cycle 2 approved; plan archived as `docs/plans/2026-12-06-slice-07-email-resend.md` (removed in Process 6; in git history at `76cb8d1`))

Historical retrospective, synthesized from the archived plan, `docs/quality/cycles/2026-12-06-feat-resend-1-email.md`, `docs/quality/cycles/2026-12-06-feat-resend-2-batch.md` and entries 26-32 of `docs/interaction-log/2026-12-06.md`.

## 1. Human Steering & Architectural Decisions

- **Slice origin (human)**: "We currently send emails via SMTP, which isn't ideal for production reliability, speed, and delivery tracking. Let's migrate ... to the Resend SDK." Added as PRD §4 with DRAFT ACs AC-07.1–07.6 and one planned cycle.
- **Batch sending added by the human mid-Gate 1**: while answering Slice 08 questions the human asked to "make use of batch send ability of resend to reduce network interaction". The Main Session verified the SDK's batch API (permissive per-email results, no attachments) first, then added AC-07.7–07.9 and split the slice into two cycles.
- **NuGet `Resend` 0.29.0 approved** (official `resend/resend-dotnet`, MIT, depends only on Microsoft.Extensions.*); **MailKit removed, no SMTP fallback**.
- **Unchanged port**: `ResendEmailSender` sits behind the existing `IEmailSender` (DIP); callers `CandidateLinkService` and `SendContract` and their failure handling stay as they were.
- **Delivery tracking stays in the Resend dashboard**: webhooks (delivered / bounced / complained) rejected for this slice, a possible later slice.
- **Plain-text bodies; no idempotency keys**: a send that times out after Resend accepted it may be retried by the outbox, as with SMTP (accepted duplicate risk).
- **Batch only for outbox H&S link emails** (max 100, no attachments); candidate links and contract emails (PDF attachment) stay single sends.
- **Batch shape**: `IEmailSender.SendBatchAsync` returns one result per message; `HsLinkService` split into `Prepare` (token in memory) and `StoreAsync`, so a new link is stored only for an accepted email and a rejected employee's previous link keeps working (AC-07.8/07.9).
- **Gate 2 (cycle 2) accepted trade-offs explicitly**: an unbounded tick (old cap `BatchSize = 20` removed; all due jobs drained in batches of 100), row locks held across the batch HTTP request (≤ 10 s), and a whole-batch resend after a crash before commit.
- **Config contract**: `RESEND_API_KEY` / `EMAIL_FROM` (`Resend:ApiKey` / `Resend:From`) replace `SMTP_*`; empty key = "email is not configured" without any network call; a key with an invalid `From` fails startup naming `Resend:From`; `scripts/e2e.mjs` forces the key empty so the E2E stack never sends mail.
- **Conventions promoted at archive** into `docs/rules/01-backend-dotnet.md` (Email) and `03-verification.md` (test kits, Resend sender tests via a fake `HttpMessageHandler`).
- **Process lesson (cycle 1)**: the Main Session re-ran gates 1-2 before and after the audit fixes; rule of thumb adopted in cycle 2: re-run the gates only after the fix round (saves about 5 min).

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `SharedKernel/ResendEmailSender.cs` (`AddResendEmail`) (c1 M1) | Singleton sender captures the SDK's typed `HttpClient`, so handler rotation never happens (stale DNS, dead pooled connections until restart). | fixed: primary handler `SocketsHttpHandler { PooledConnectionLifetime = 2 min }`. |
| should-fix | `ResendEmailSenderTests.cs` (c1 M2) | 10 s timeout test read only the factory client, not the SDK's. | fixed, still indirect: asserts typed-client name `IResend`, factory timeout, and a cancellable token on the SDK request (no reflection into `ResendClient`). |
| should-fix | `docs/slices/07-email-resend.md` AC-07.6 (c1 L1) | No test named for AC-07.6. | fixed: `AC_07_6_The_email_port_is_Resend_and_no_SMTP_library_is_referenced`. |
| nit | `ResendEmailSender.cs` attachment mapping (c1 N1) | `Content.ToArray()` copies the bytes once more. | not a defect: one extra copy of a ≤ 10 MB PDF; the SDK needs `byte[]`. |
| should-fix | `EmailOutboxConcurrencyTests.cs`, `EmailOutboxProcessor.cs` claim (c2 F1) | §3 lock tests covered one job / one employee; multi-row `SKIP LOCKED` claim and multi-employee share lock untested. | fixed: `EmailOutboxBatchLockTests` (2 tests) with mutation evidence (removing `SKIP LOCKED` / `FOR SHARE` fails each). |
| should-fix | `EmailOutboxProcessor.cs` result-count check (c2 F2) | Branch for a sender returning the wrong number of results untested. | fixed: `AC_07_9_A_sender_that_returns_the_wrong_number_of_results_fails_every_job_and_stores_no_link`. |
| should-fix | `EmailOutboxProcessor.ProcessDueAsync` (c2 F3) | Tick now unbounded, undocumented. | fixed: doc note on `ProcessDueAsync` and `EmailOutboxWorker`; behaviour accepted by the human at Gate 2. |
| should-fix | `EmailOutboxProcessor.ProcessBatchAsync` comment (c2 F4) | Crash-resend comment undersold the blast radius (whole batch, up to 100 duplicates). | fixed: comment reworded; duplicates carry links that were never stored. Risk accepted by the human at Gate 2. |

Remaining nits (c1 L2 package order, c2 F5 long line) were fixed.

## 3. Drift & Tech Debt Watch

- **OPEN, production**: the human must verify the sending domain in Resend, create a sending-only API key, and set `RESEND_API_KEY` and `EMAIL_FROM` in the VPS `~/coresuite/.env`. Until then email is off in production: outbox jobs fail with back-off and can be retried from the Email outbox page; contract sends return `502`.
- **Duplicate emails after a crash**: no idempotency keys; a crash between Resend's accept and the commit resends the whole batch (up to 100 emails with links that were never stored). Revisit if users report duplicates or Resend idempotency becomes cheap to adopt.
- **Locks held across the batch HTTP call** (≤ 10 s timeout) and **unbounded tick**. Revisit if outbox volume grows enough that a tick delays copy-new-link or status changes noticeably.
- **Timeout test is indirect** (c1 M2): no proof the SDK's internal client uses the 10 s timeout. Revisit on any `Resend` package upgrade.
- **SDK permissive-batch mapping** relies on accepted ids in `Data` (no index) and rejected ones in `Errors` by request index. Re-verify with the fake-handler tests on any SDK upgrade.
- **No in-app delivery tracking** (webhooks out of scope); bounces are visible only in the Resend dashboard.
- Slice 08 (email templates, ACs CONFIRMED 2026-12-06) builds on this port and is next on the roadmap.

## 4. Time & Token Usage

Historical: aggregated from `docs/quality/README.md` rows and the agent tables of the two cycle records. Sub-agents ran on Sonnet, the Main Session on `claude-opus-5-5`. Cycle 1's wall time covers the whole session to hand-over, including the Slice 06 3b pipeline record and Slice 08 Gate 1a planning.

| Cycle | Sub-agent runs | Sub-agent tokens | Main active | Wall (human / background) | Fix rounds |
|---|---|---|---|---|---|
| 1 (`feat/resend-1-email`) | backend-dev 65,791 + 73,114 (fix); auditor 32,423 | 171,328 | 22 min 56 s | 4 h 25 min (3 h 36 min / 25 min 49 s) | 1 |
| 2 (`feat/resend-2-batch`) | backend-dev 106,911 + 119,967 (fix); auditor 53,479 | 280,357 | 8 min 22 s | 1 h 22 min (44 min 1 s / 30 min 20 s) | 1 |
| **Total** | | **451,685** | **31 min 18 s** | **5 h 47 min** | **2** |

Most wall time was waiting on the human (Gate 1 questions for Slices 07 and 08 in cycle 1).

## 5. Diff Footprint

Historical: aggregated from the "Diff size" tables of the cycle records (`scripts/diff-size.mjs main`, before each commit). No single merge-range output exists for the slice.

| Cycle | Prod files (+ / −) | Test files (+ / −) | Docs (+ / −) | Tests after (unit / integration / frontend / E2E) | Pipeline |
|---|---|---|---|---|---|
| 1 | 12 (+100 / −96) | 10 (+224 / −144) | 9 (+126 / −12) | 441 / 645 / 513 / passed | success 47609239219 |
| 2 | 6 (+184 / −58) | 4 (+424 / −0) | 4 (+7 / −3, before archive and rule updates) | 451 / 652 / skipped / not run | success 47616115897 |
| **Total** | **18 (+284 / −154)** | **14 (+648 / −144)** | | | all green |

Cycle 1 exceeded the ~10 production-file limit by two, but only 3 files carried code (`ResendEmailSender.cs`, `Program.cs`, the csproj); the rest were config, one deleted file and comment-only edits. `SmtpEmailSenderTests.cs` and `SmtpMessageTests.cs` were deleted with the code they tested and replaced by `ResendEmailSenderTests.cs` (17 tests).
