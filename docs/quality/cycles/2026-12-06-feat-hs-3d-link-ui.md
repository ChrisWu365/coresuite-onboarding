# Quality record: Slice 05 cycle 3d (`feat/hs-3d-link-ui`)

- **Date merged**: 2026-12-06
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-slice-05-hs-acknowledgements.md`)
- **Scope**: frontend only plus E2E. H&S link panel on the employee page ("Copy new link" with confirm, "Email link"), public portal page `/hs/$token` (items, PDF download through the token endpoint, one-click acknowledge, blocked states), shared portal states moved to `features/hr/shared/`, `scripts/e2e.mjs` starts the E2E stack with SMTP disabled. No backend, API or migration change.
- **ACs**: AC-05.11 (UI), 05.11a, 05.12 (UI); also 05.15 / 05.20 UI states

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. the 3c pipeline check) | 6 min 54 s (1 h 2 min wall, before the merge) | 15,375 / 75,953 / 2,504,633 | 21 |
| Sub | `frontend-dev` | Sonnet | frontend implementation + E2E | 13 min 52 s | 108,351 | 36 |
| Sub | `frontend-dev` (resumed) | Sonnet | audit fixes F1-F5 | 7 min 43 s | 120,711 | 11 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 2 min 37 s | 68,160 | 16 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `frontend/e2e/hs-portal.spec.ts:94-111`, `hs-link-panel.tsx:34-40` | The link email queued by the assignment issues a fresh link when sent, invalidating a link copied right after assigning; the E2E passed only because SMTP is unset, and the same race exists in production | fixed in the test / UI (frontend-dev: `scripts/e2e.mjs` forces `SMTP_HOST=''`, confirm dialog warns); production behaviour deferred → Slice 05 cycle 3e (human chose option A at Gate 2) |
| F2 | should-fix | `hs-portal-page.test.tsx:194-202` | No test for content 404 followed by a list 404 ("link not valid") | fixed (frontend-dev) |
| F3 | nit | `hs-portal-item.tsx:22,30` | A superseded item vanished without explanation | fixed (frontend-dev: page-level status message) |
| F4 | nit | `hs-link-panel.tsx:42-46` | After "Email link" the panel kept showing a link the email will replace | fixed (frontend-dev) |
| F5 | nit | `hs-link-panel.tsx:92-96` | Dialog error survived Cancel | fixed (frontend-dev) |

## Diff size

| Category | Files | Lines + / − |
|---|---|---|
| production | 14 | +434 / −41 |
| tests | 3 | +553 / −0 |
| generated | 1 | +21 / −0 |
| docs | 4 | +16 / −4 |

Hand-written production files: 14 (over the limit of about 10): 4 are import-only edits from moving the shared portal states (boundary rule) and 1 is `scripts/e2e.mjs` (audit fix F1); the feature itself is 9 as planned.

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 2 min | 6 min 54 s | 24 min 14 s | 30 min 56 s |

Longest Main Session tool calls:
- 1 min 29 s: frontend gates re-run
- 1 min 16 s: browser E2E re-run
- 0 min 1 s: plan read

Speed-ups for the next cycle: none.

## Changes to existing tests

None (candidate portal tests unchanged; the moved states keep their behaviour).

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors (dev run); Main re-run skipped (no backend change) |
| Backend tests | 420 / 557 (dev run); Main re-run skipped (no backend change) |
| Frontend lint, type-check, tests, build | 458 |
| Browser E2E | passed (12 tests, incl. new `hs-portal.spec.ts`) |
| Pipeline on `main` | success, run 47549091773 (backend, frontend, e2e, sonar, deploy) |

## Human decisions at the gates

- Gate 1b: approved all three defaults: confirm before "Copy new link", no download required before acknowledging, one-click acknowledge.
- Gate 2: approved; for F1's production behaviour chose option A: new cycle 3e where "Copy new link" cancels a still-pending link email (new `Cancelled` outbox state).
