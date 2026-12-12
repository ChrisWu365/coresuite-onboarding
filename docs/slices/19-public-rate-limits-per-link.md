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

Status: **DRAFT** (to be drafted and confirmed at Human Gate 1a).
