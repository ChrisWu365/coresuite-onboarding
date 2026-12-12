# Slice 19 retrospective: Public rate limits per link

- **Slice doc**: `docs/slices/19-public-rate-limits-per-link.md` (ACs AC-19.1–19.10; supersedes AC-02.38)
- **Branch(es)**: `feat/19-public-rate-limits-per-link`
- **Delivered**: 2026-12-12 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Per-IP caps at 10x one link** (300 lookups / 100 uploads / 1,200 writes per minute): chosen over a lower flood cap, because about ten candidates on one site Wi-Fi at full speed must fit (recommended)
- **One IP cap per policy** over one shared cap: an upload burst from one group must not block another group's form saves (recommended)
- **Log names which limit refused** (`<policy>` vs `<policy>-ip`) over keeping the policy name only: a shared-Wi-Fi refusal must be told apart from one candidate hammering their link (recommended)
- **E2E stack raises only the per-IP caps**, per-link limits as in production: replaces the slice 14 fix-branch workaround with the root-cause fix (recommended)
- **Unknown / expired tokens counted per token string**, protected by the IP cap only: a database lookup before the limiter would put a query in front of the flood guard (recommended)
- **Edge-case tests trimmed at Gate 1b**: the human asked whether the expanded edge-case list was production-necessary or excessive. Outcome: test our own logic (keys, validation, route coverage), not the framework's limiter; concurrency and missing-key cases dropped, boundary checks folded into existing tests, a structural "every public-policy endpoint has a `{token}` route value" test added instead of one hand-picked H&S route. Written as the new rule in `docs/rules/03-verification.md` §6 "Edge cases earn their test" (recommended)
- **Design**: per-link limits as `IRateLimiterPolicy<string>` keyed by SHA-256 of the token; per-IP caps as the `GlobalLimiter`, because ASP.NET Core acquires the global limiter first, which gives AC-19.5 for free (recommended)

## 2. Code Auditor Findings

Found before the audit, in the `backend-dev` report, and fixed in the same cycle: the middleware calls the global limiter's `AttemptAcquire` and, after an endpoint refusal, `AcquireAsync` again; fixed-window permits are not refunded, so a link-refused request paid the IP cap twice. The agent had proposed leaving it; fixed with `ChargeOncePerRequestLimiter` (per-request flag in `HttpContext.Items`) and an exact-count test, seen failing without the decorator. Also: `PublicRateLimitTests.cs` had grown to 313 lines, split into partials.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `scripts/compose.test.mjs:91` | AC-19.10 test title carried no AC ID | fixed |
| should-fix | `PerLinkRateLimitPolicy.cs` | No test that the limiter key never holds the raw token (AC-19.7 second half) | fixed (`PerLinkRateLimitPolicyTests`, seen failing with the raw key) |
| nit | `PublicRateLimiting.cs`, `PerLinkRateLimitPolicy.cs` | Fixed-window options and the policy-name lookup duplicated | fixed (`PerMinute`, `PolicyOf`) |
| nit | `PublicRateLimitTests.Config.cs` | Vacuous `Assert.NotNull` in the equal-cap test | fixed (`Record.Exception`) |

## 3. Drift & Tech Debt Watch

- `ChargeOncePerRequestLimiter` depends on the middleware's two-phase acquire (`AttemptAcquire`, then `AcquireAsync` on the same `HttpContext`). Revisit when ASP.NET Core's `RateLimitingMiddleware` changes in a major upgrade; `A_request_refused_by_its_link_is_charged_once_to_the_ip_cap` pins the count and will fail if the behaviour shifts.
- A link-refused request still counts once against its IP cap (intended: it reached the server).
- With production per-link limits on the E2E stack, a future Playwright journey doing more than 30 lookups or 10 uploads on one link within a minute would hit 429; split such a journey across links or slow it, never raise the per-link limits in the override.

## 4. Time & Token Usage

- **Agent time**: 0:40 = active 9 min + waiting on background work 31 min (one Main Session). The Gate 1a / 1b design was done in the same session.

```text
Session f96bfeaa-fd9a-4453-99d2-297a68e25af0  2026-12-12 03:35Z → 2026-12-12 04:45Z (wall 1 h 10 min)
  Branches: main, feat/19-public-rate-limits-per-link
  Models: claude-opus-5-5
  Active 9 min 6 s | 34 requests | 27 tool calls | output 29,749 | fresh input 98,828 | cache read 3,180,273
  Wall split: active 9 min 6 s | waiting on the human 30 min 18 s | waiting on background work 31 min 8 s
  Time per tool: Bash 21× 3 min 56 s | SendMessage 2× 0 min 1 s | Agent 2× 0 min 0 s | ToolSearch 1× 0 min 0 s
      3 min 18 s  Bash: Gate 4: browser E2E against isolated stack
      0 min 14 s  Bash: Read PRD §9, find rate-limit code, read E2E compose overrides
       0 min 8 s  Bash: Tag compose test with AC-19.10 and rerun it
       0 min 5 s  Bash: Gate 1: zero-warning backend build
       0 min 3 s  Bash: Gate 2: full backend test suite
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | implementation | 8 min 0 s | 92,534 | 40 |
| `backend-dev` | sonnet | fix: IP double charge, file split | 11 min 49 s | 103,362 | 48 |
| `code-auditor` | sonnet | audit | 1 min 45 s | 72,220 | 7 |
| `backend-dev` | sonnet | fix: audit findings 2-4 | 1 min 37 s | 111,420 | 5 |

## 5. Diff Footprint

Measured on the working tree before the commit (`node scripts/diff-size.mjs`, working tree incl. untracked vs `main`).

```text
| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 9 | +614 / −196 |
| docs | 3 | +24 / −6 |
| production | 6 | +174 / −35 |

Hand-written production files: 6 (+174 / −35)
```
