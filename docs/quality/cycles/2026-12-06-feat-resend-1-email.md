# Quality record: Slice 07 cycle 1 (`feat/resend-1-email`)

- **Date merged**: 2026-12-06
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-slice-07-email-resend.md`)
- **Scope**: `ResendEmailSender` (Resend .NET SDK 0.29.0) replaces `SmtpEmailSender` behind the unchanged `IEmailSender`; MailKit removed. Settings `Resend:ApiKey` / `Resend:From` (`RESEND_API_KEY`, `EMAIL_FROM`), startup check for a key without a valid sender, 10 s timeout, 2-minute pooled-connection lifetime, E2E stack forces the key empty.
- **ACs**: AC-07.1–07.6.

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole session to the hand-over (incl. 3b pipeline record, Slice 07/08 planning and Gate 1a/1b) | 22 min 56 s (4 h 25 min wall) | 37,186 / 137,806 / 4,229,370 | 37 |
| Sub | `backend-dev` | Sonnet | implementation (gates 1-3) | 11 min 15 s | 65,791 | 17 |
| Sub | `backend-dev` | Sonnet | fix round (resumed; gates 1-2) | 5 min 51 s | 73,114 | 6 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 0 min 53 s | 32,423 | 6 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| M1 | should-fix | `ResendEmailSender.cs` (`AddResendEmail`) | Singleton sender captures the SDK's typed `HttpClient`, so handler rotation never happens (stale DNS / dead pooled connections until restart). | fixed (`backend-dev`): primary handler `SocketsHttpHandler { PooledConnectionLifetime = 2 min }`. |
| M2 | should-fix | `ResendEmailSenderTests.cs` | 10 s timeout test read the factory client only, not proving the SDK's client has it. | fixed (`backend-dev`): asserts the typed-client name is `IResend` (the SDK's registration), the factory timeout, and that the SDK's request carries a cancellable token; still indirect (no reflection into `ResendClient`). |
| L1 | should-fix | `docs/slices/07-email-resend.md` AC-07.6 | No test named with AC-07.6. | fixed (`backend-dev`): `AC_07_6_The_email_port_is_Resend_and_no_SMTP_library_is_referenced`. |
| L2 | nit | `backend/Directory.Packages.props` | Package list not alphabetical. | fixed (`backend-dev`). |
| N1 | nit | `ResendEmailSender.cs` attachment mapping | `Content.ToArray()` copies the bytes once more. | not a defect: one extra copy of a contract PDF (≤ 10 MB) per send; the SDK needs a `byte[]`. |

## Diff size

From `node scripts/diff-size.mjs main` (staged, before the commit).

| Category | Files | Lines + / − |
|---|---|---|
| production | 12 | +100 / −96 |
| tests | 10 | +224 / −144 |
| generated | 0 | +0 / −0 |
| docs | 9 | +126 / −12 |

Hand-written production files: 12 (over the limit of about 10: only 3 carry code, `ResendEmailSender.cs`, `Program.cs`, the csproj; the rest are config files (`.env.example`, compose, CI comment, `e2e.mjs`, packages props), one deleted file and three comment-only edits).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 4 h 25 min | 22 min 56 s | 3 h 36 min | 25 min 49 s |

Longest Main Session tool calls:
- 4 min 49 s Gates 1-2 (first re-run, before the fixes)
- 4 min 34 s Gates 1-2 (after the fixes)
- 4 min 21 s Gate 4: browser E2E

Speed-ups for the next cycle: the Main Session re-ran gates 1-2 before the audit fixes and again after them; when an audit runs in parallel, re-run the gates only after the fix round (saves about 5 min, same evidence since the final code is what is checked).

## Changes to existing tests

- `EmailOutboxItemTests.cs`, `EmailOutboxAdminKit.cs`, `EmailOutboxListTests.cs`, `email-outbox-page.test.tsx`, `email-outbox-retry.test.tsx`: the arbitrary `lastError` fixture string `"SmtpException"` renamed to `"ResendException"`; assertions unchanged.
- `ApiFactory.cs`, `hs-portal.spec.ts`: comments only.
- `SmtpEmailSenderTests.cs`, `SmtpMessageTests.cs` deleted with the code they tested; replaced by `ResendEmailSenderTests.cs` (17 tests).

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 441 / 645 |
| Frontend lint, type-check, tests, build | 513 |
| Browser E2E | passed |
| Pipeline on `main` | success, run 47609239219 (backend, frontend, e2e, sonar, deploy all green) |

## Human decisions at the gates

- Gate 1a/1b (2026-12-06): Resend SDK 0.29.0 approved, SMTP removed with no fallback, delivery tracking stays in the Resend dashboard, batch sending for the outbox added (cycle 2).
- Gate 2 (2026-12-06): APPROVED. The VPS needs `RESEND_API_KEY` / `EMAIL_FROM` in `~/coresuite/.env`; without them email is off after deploy.
