# Slice 19: Public rate limits per link

## Goal
Candidates who share one IP address (a site's Wi-Fi, a mobile carrier's NAT) are not refused because of each other: the public portal's limits are counted per link, with a higher per-IP cap as a flood guard (PRD §9).

## Scope
- The public lookup, upload and write policies count requests per link token, keeping the current per-minute values per link.
- A separate per-IP cap on the same endpoints, higher than one candidate's need, so requests with made-up tokens are still limited.
- The 429 answer and its `Retry-After` and the rate-limit log entry (AC-18.7) stay as they are.

## Out of scope
Limits on the authenticated admin API; a distributed limiter (single node, no Redis); per-tenant limits; admin-configurable limits.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-12, Gate 1a; recommended defaults accepted). Supersedes AC-02.38 ("the limit is per client IP"): its test is rewritten to this slice's rules, not deleted.

"Link" means the `{token}` route value of `/api/public/candidates/{token}/...` and `/api/public/hs/{token}/...`, valid or not. Per-link defaults stay as today: lookups 30, uploads 10, writes 120 per minute.

- **AC-19.1** Given several links used from one client IP, when each link makes up to its own per-minute budget of a policy, then none of those requests gets 429 (e.g. 11 candidates on one site Wi-Fi each upload 10 files in one minute).
- **AC-19.2** Given a link that has used its budget of a policy in the current minute, when it calls an endpoint of that policy again, from the same or another IP, then the answer is 429; another link from the same IP is unaffected.
- **AC-19.3** Per link, the lookup, upload and write budgets stay separate, as today: using up one does not reduce the others, and the routes keep their current policy.
- **AC-19.4** Given one client IP, when its requests to one policy's endpoints, over all links (valid or made up), exceed that policy's per-IP cap in a minute, then further requests from that IP get 429; another IP is unaffected. Default caps: lookups 300, uploads 100, writes 1,200 per minute (10x one link).
- **AC-19.5** A request refused by the per-IP cap does not use any link's budget.
- **AC-19.6** Every 429, whether a link or an IP limit refused it, keeps today's answer: problem details, `Retry-After`, `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`.
- **AC-19.7** Each refusal writes one Warning entry with the policy name, the route template and the client IP (AC-18.7); the policy name tells a link limit from an IP cap. No log entry and no limiter key in memory holds the raw token (partitions are keyed by a hash of it).
- **AC-19.8** The per-IP caps are read from `RateLimiting:Ip<Lookups|Uploads|Writes>PerMinute` like the per-link values (whole number 1-100,000); a value outside that range, or a per-IP cap below its per-link limit, stops startup with an error naming the key.
- **AC-19.9** Administrator endpoints stay unlimited.
- **AC-19.10** The E2E stack (`docker-compose.e2e.yml`) runs the production per-link limits and raises only the per-IP caps, because every Playwright journey calls from one IP; the raised per-link values are removed.
