# Quality record: Slice 06 cycle 3b (`feat/lifecycle-3b-dashboard-ui`)

- **Date merged**: 2026-12-06
- **Plan**: `docs/plans/2026-12-06-slice-06-lifecycle-offboarding-dashboard.md` (archived with this merge)
- **Scope**: Admin dashboard at `/` (replaces the redirect to `/sites`) with four independent panels: review queue (count + candidate links), onboarding (contract / H&S / sites badges, "Ready to activate"), site headcount (incl. 0) and recent activity (latest 20, Pacific/Auckland). Each panel has its own query, loading, error with Retry and empty state. The Dashboard nav item became a link; sign-in now lands on `/`. Unit tests and a dashboard E2E.
- **ACs**: AC-06.13–06.17 (UI).

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. the 3a pipeline record) | 6 min 19 s (41 min 38 s wall, before the hand-over) | 9,709 / 52,732 / 1,588,919 | 18 |
| Sub | `frontend-dev` | Sonnet | implementation (all four gates) | 19 min 54 s | 81,651 | 35 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 0 min 37 s | 42,653 | 5 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| L1 | low | `dashboard-panel.tsx:16-17` | `<section aria-label={title}>` repeats the visible `<h2>`; `aria-labelledby` would be cleaner. | not a defect: both give the same accessible name, which tests and E2E locate by. |
| L2 | low | `dashboard-panel.tsx:18` | "Loading…" has no `role="status"`. | not a defect: matches every other loading state in the app; no AC asks for a live region. |
| L3 | low | `activity-panel.tsx:19` | List key `occurredAt-entityId-action` can collide. | fixed (Main Session): the auditor rated it unlikely, but offboarding completion writes one `SiteAssignmentEnded` per assignment in the same instant, so the key now includes the position. |

## Diff size

From `node scripts/diff-size.mjs main` (working tree incl. new files, before the commit; docs count excludes this record and the plan).

| Category | Files | Lines + / − |
|---|---|---|
| production | 11 | +235 / −7 |
| tests | 15 | +319 / −20 |
| generated | 0 | +0 / −0 |
| docs | 3 | +7 / −2 |

Hand-written production files: 11 (over the limit of about 10 by one: the OIDC callback's landing page, found when the first E2E run failed).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 41 min 38 s | 6 min 19 s | 15 min 51 s | 19 min 28 s |

Longest Main Session tool calls:
- 1 min 41 s Gate 4: browser E2E
- 1 min 41 s Gate 3: frontend gates
- 0 min 6 s Gate 1: backend build

Speed-ups for the next cycle: when a cycle changes a landing route, tell the dev agent to grep for hard-coded redirects to the old route (`callback.tsx`) and E2E URL assertions up front; the first E2E run failed 12 specs on it.

## Changes to existing tests

- `routes/index.test.tsx`: the redirect-to-`/sites` test replaced by "`/` shows the Dashboard, link highlighted, URL stays `/`".
- `app-shell.test.tsx`: Dashboard is now a link (Contracts still disabled).
- `routes/auth/callback.test.tsx`: sign-in lands on `/`.
- E2E `activation`, `apply`, `auth`, `candidates`, `contracts`, `employees`, `hs-portal`, `offboarding`: `/sites$/` → `/$/`; `email-outbox`: waits for the Dashboard heading instead of Sites; `auth`: adds a Dashboard heading assertion; `sites`: clicks the Sites nav link first. The audit confirmed nothing was weakened.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | dev run: 435 / 645; Main re-run skipped (no backend change) |
| Frontend lint, type-check, tests, build | 513 |
| Browser E2E | 15 / 15 |
| Pipeline on `main` | success (run 47586352410: backend, frontend, e2e, sonar, deploy all success) |

## Human decisions at the gates

- Gate 2 (2026-12-06): APPROVED, including the sign-in landing page change from `/sites` to `/`.
