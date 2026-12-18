# Slice 32 retrospective: Account security and two-factor sign-in

- **Slice doc**: `docs/slices/32-account-security.md` (ACs AC-32.1–32.16, AC-38.1–38.13)
- **Branch(es)**: `feat/32-account-security`
- **Delivered**: 2026-12-18 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Password minimum**: 8 characters instead of the drafted 12, because every member uses two factors (NIST 800-63B allows 8 with MFA) (against the recommendation: 12 characters).
- **Two-factor for every member**, not only `Owner`, and never switched off; asked back after "8 characters, with MFA" was ambiguous (recommended in the follow-up question; the first draft had proposed optional for non-owners).
- **Common-password list, trust this browser for 30 days, an email on every password change or reset (new AC-32.16)**: defaults taken (recommended).
- **QR code**: NuGet `QRCoder` approved over showing the key only (recommended).
- **Account emails**: in-memory bounded channel with one background sender, chosen over a stored outbox; an email queued in the second before a restart is lost (recommended, trade-off named at Gate 1b).
- **Lost phone and recovery codes**: `deploy/reset-two-factor.sql` and a `deploy/README.md` section until slice 42 (recommended).
- **Gate 2 (human, 2026-12-18)**: CA5350 resolved as a visible exception, `HMACSHA1.HashData` with one `[SuppressMessage]` on `Totp.Code` and the RFC 6238 reason, over keeping `IncrementalHash` that the analyzer does not check (recommended; checked: without the attribute the build fails on CA5350). The longer E2E timeouts accepted (recommended). The slice stays one although it reached 73 production files against the 60-file threshold: "do not split" (recommended).
- **Design choices without a gate question**: everyone is sent through the second step by one `SignInManager` override (`IsTwoFactorEnabledAsync` always true); the security stamp is checked on every cookie use (`ValidationInterval = 0`), stored in the refresh token and compared on every grant; own TOTP check because Identity's accepts a code more than once.

## 2. Code Auditor Findings

One audit round (Sonnet).

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `Identity/Security/AccountEmailWorker.cs:34` | A Resend timeout (`TaskCanceledException`) escaped both catches and stopped the host. | fixed (`when (!ct.IsCancellationRequested)`, unit test with a timing-out send and the queue-full path) |
| must-fix | `frontend/e2e/auth.setup.ts:34` | "Continue to CoreSuite" located as a button; it is a link, so every E2E project would fail. | fixed |
| should-fix | `Identity/Security/Totp.cs:30` | `IncrementalHash.CreateHMAC(SHA1)` keeps the analyzer (CA5350) from flagging the SHA-1 HMAC that RFC 6238 requires: a workaround, not a visible exception. | fixed (option A approved at Gate 2: `HMACSHA1.HashData` and one scoped `[SuppressMessage]` with the reason; listed in `01-backend-dotnet.md` §6) |
| should-fix | `Identity/Security/ProtectedUserStore.cs:58` | Recovery codes (32 bits of entropy) hashed with unkeyed SHA-256: recoverable from a database copy in minutes. | fixed (keyed HMAC-SHA256 blind index over user id and code) |
| should-fix | `IntegrationTests/ApiFactory.cs` | 258 lines. | fixed (174 lines; helpers moved out) |
| should-fix | tests | No test that `audit_logs` is append-only, no antiforgery test per account POST, two fixed `Task.Delay(300)` waits. | fixed |
| should-fix | `Identity/Security/SecuritySetup.cs:42`, `SetupTwoFactor.cshtml.cs` | The 15-minute half-way cookie survived a password reset: whoever passed the password step with the old password could finish set-up afterwards. | fixed (stamp in the half-way cookie, checked by the one method both pages use; tests) |
| nit | `frontend/e2e/account-security.spec.ts:34`, `support/sign-in.ts` | Test timeout raised to 240 s; the helper waits up to 30 s for a new code step. | accepted by the human at Gate 2 (computed wait, cause in AC-38.5; the setup project uses `setup.slow()` for the same reason) |
| nit | `TwoFactorChangeTests.cs` | Exactly 250 lines. | fixed (split) |
| nit | `Auth/AccountLinks.cs` | Third copy of the `App:PublicUrl` origin logic. | not a defect yet: extract one helper when a fourth appears (§3) |
| nit | `Auth/AccountRateLimiting.cs` | One sign-in counter for login, code, set-up, move and recovery pages. | not a defect: matches AC-32.10; noted in §3 |
| nit | `frontend/e2e/account-security.spec.ts` | `link.or(button).first()` for a link. | fixed |

Gate 4 found one defect the audit could not: the setup project cleared cookies to sign in again, but the SPA keeps its tokens in session storage, so the trusted sign-in never happened. Fixed by the Main Session (a new browser context; `setup.slow()` for the wait on the next code step).

## 3. Drift & Tech Debt Watch

- **Size**: 73 production files (`diff-size.mjs`) against 48 estimated at Gate 1b and the 60-file threshold the human set for splitting. Of the 73, 11 are configuration, lock files, the password list and its notice; the estimate missed the Razor view/model pairs' helpers (`AccountViews`, `FieldErrors`, `PasswordRule`, partials). Trigger: the next slice's Gate 1 count names every `.cshtml` and helper.
- **Deploy**: every member must set up two-factor at the next sign-in, and refresh tokens from before the deploy are refused once (no stamp in them). The manual reset is `deploy/reset-two-factor.sql`.
- **Sign-in limit**: one counter of 20 POSTs per minute per IP over all sign-in pages; a sign-in is two POSTs, so an office behind one address gets about 10 sign-ins a minute. Trigger: a customer office with many members behind one address.
- **`AccountTwoFactor` in `CoreSuite.Api`** opens a transaction on `IdentityDbContext` (it needs `TokenRevoker`). Rule 1 covers controllers only. Trigger: if `TokenRevoker` moves into the Identity module, move this too.
- **`TwoFactorAuthenticatorSignInAsync`** reads the half-way cookie inside the framework without the stamp check; the page calls the guarded method first in the same request.
- **One-hour reset expiry** is tested as configuration only (the framework's expiry check has no clock hook).
- **`AccountLinks.Origin`** is the third copy of the public-URL logic (`CandidateLinkService`, `HsLinkService`).
- **Local flake**: `ObservabilityExportTests.The_email_outbox_sends_its_jobs_promptly_while_the_exporters_are_dead` failed once in the full local run (11 s against a 10 s limit, three collections in parallel) and passed alone (3/3). Not changed by this slice. Trigger: a failure in CI.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 2:16 up to Human Gate 2 = 38 min active + 1 h 38 min waiting on background work.

```text
Session 5560376e-1364-449e-aab9-6ea075c9ff34  2026-12-18 02:35Z → 2026-12-18 05:38Z (wall 3 h 2 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/32-account-security
  Models: claude-opus-5-5
  Active 38 min 10 s | 78 requests | 69 tool calls | output 64,849 | fresh input 195,556 | cache read 11,605,188
  Wall split: active 38 min 10 s | waiting on the human 46 min 6 s | waiting on background work 1 h 38 min
  Time per tool: Bash 54× 25 min 12 s | AskUserQuestion 1× 2 min 10 s | Agent 7× 0 min 15 s | Edit 2× 0 min 2 s | Read 3× 0 min 1 s | SendMessage 1× 0 min 0 s
      10 min 0 s  Bash: Gate 2: full backend test suite
       5 min 6 s  Bash: Gate 3: frontend lint, type-check, unit tests and build
      4 min 31 s  Bash: Give the setup step more time and re-run gate 4
      2 min 10 s  AskUserQuestion: (no description)
       2 min 3 s  Bash: Gate 4: browser E2E against the isolated stack
```

The session ran on after this report (two gate 4 runs, retrospective, Gate 2); the figures cover it up to here.

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `general-purpose` | Sonnet | Gate 1b prototype | 3:36 | 103,051 | 14 |
| `backend-dev` | Sonnet | contract freeze | 2:47 | 35,517 | 8 |
| `backend-dev` (fresh) | Sonnet | run A: passwords, sessions, history | 20:54 | 257,359 | 61 |
| `frontend-dev` | Sonnet | implementation (sidebar link, E2E helper, 22 specs) | 10:18 | 83,248 | 21 |
| `backend-dev` (fresh) | Sonnet | run B: two-factor | 45:21 | 41,182 (as reported) | 92 |
| `code-auditor` | Sonnet | audit of the slice | 10:41 | 194,285 | 40 |
| same `frontend-dev` | Sonnet | audit fixes | n/a | 2,638 (Δ) | 1 |
| `backend-dev` (fresh) | Sonnet | audit fixes | 13:28 | 116,771 | 43 |

### Improvement

- **Rework share**: 14% = 119,409 / 834,051 (backend audit fixes 116,771 + frontend audit fixes 2,638). Slice 41 was 8%, slices 37, 39 and 40 were 45-48%. The two gate 4 fixes were Main Session work and are not in the figure.
- **Largest avoidable cost**: two extra gate 4 runs (about 9 minutes of stack build and Playwright) because the E2E setup project was written before the pages existed and could not be run: `context.clearCookies()` does not sign the SPA out (tokens in session storage), and the second code sign-in needed more than the 30 s test timeout.
- **Result of the last change** (`frontend-dev` runs every spec importing a changed `src/test/` file): **keep**. Gate 3 passed on the first run; this slice changed no file under `src/test/`, so the rule was not exercised: no evidence either way.
- **One change for the next slice** (approved at Gate 2, made in this commit): add to `docs/rules/reference/tests-and-briefs.md` and to `.claude/agents/frontend-dev.md`: an E2E step that needs a signed-out browser opens a new browser context, because `clearCookies()` leaves the SPA's session storage signed in. Adds no gate and removes none.

## 5. Diff Footprint

```text
Range: main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 3 | +845 / −0 |
| tests | 61 | +3157 / −351 |
| docs | 11 | +462 / −24 |
| production | 73 | +41048 / −46 |

Hand-written production files: 73 (+41048 / −46)
```

38,451 of the added production lines are the common-password list (`common-passwords.txt`). Measured before the last two gate 4 edits to `frontend/e2e/auth.setup.ts`.
