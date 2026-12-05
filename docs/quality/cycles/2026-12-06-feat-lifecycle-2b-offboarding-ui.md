# Quality record: Slice 06 cycle 2b (`feat/lifecycle-2b-offboarding-ui`)

- **Date merged**: 2026-12-06
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...`)
- **Scope**: Offboarding UI: "Start offboarding" dialog (required date, notes ≤ 2000) for `OnboardingInProgress` / `Active`, "Complete offboarding" confirmation for `OffboardingInProgress`, offboarding date / end date / notes on the employee detail, all four lifecycle statuses in the employee list filter; unit tests and an offboarding E2E.
- **ACs**: AC-06.6–06.11 (UI paths).

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. the 2a pipeline record) | 4 min 17 s (43 min 20 s wall, before the hand-over) | 7,766 / 49,420 / 1,257,681 | 14 |
| Sub | `frontend-dev` | Sonnet | implementation (all four gates) | 11 min 6 s | 58,467 | 16 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 0 min 32 s | 32,936 | 9 |
| Sub | `frontend-dev` (resumed) | Sonnet | audit fixes (all four gates) | 10 min 56 s | 72,266 | 9 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| M1 | major | `complete-offboarding-dialog.tsx`, `start-offboarding-dialog.tsx`, `offboarding-actions.tsx` | After a 409 the dialogs showed the error but did not refetch, so the page kept the stale status and still offered the refused action. | fixed: on a 409 the dialog closes, the employee queries are invalidated, and the message stays as a `role="alert"` in `OffboardingActions` (mounted even when no action remains); tested per dialog. |
| m1 | minor | `offboarding.test.tsx` | No tests for 404, failed requests, or the pending / double-submit state. | fixed: 404, 500 and deferred-response (dialog stays open, buttons disabled, one POST) tests per dialog. |
| m2 | minor | `employee-details-card.tsx:62` | Multi-line offboarding notes collapsed into one paragraph. | fixed: `whitespace-pre-wrap break-words`. |
| n1 | nit | `frontend/e2e/offboarding.spec.ts:60` | Hard-coded offboarding date. | fixed: date computed one week from today. |
| n2 | nit | `frontend/e2e/offboarding.spec.ts:65,71` | Badge located with `h1 + span`. | not a defect: same commented selector as `activation.spec.ts` (the history list can contain the status text). |

## Diff size

From `node scripts/diff-size.mjs` (working tree incl. untracked, before the commit; docs count excludes this record and the plan).

| Category | Files | Lines + / − |
|---|---|---|
| production | 5 | +242 / −1 |
| tests | 5 | +406 / −0 |
| generated | 0 | +0 / −0 |
| docs | 3 | +7 / −2 |

Hand-written production files: 5 (within the limit of about 10).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 43 min 20 s | 4 min 17 s | 16 min 35 s | 22 min 28 s |

Longest Main Session tool calls:
- 2 min 54 s Gate 4: browser E2E
- 1 min 35 s Gate 3: frontend gates
- 0 min 1 s pipeline check

Speed-ups for the next cycle: brief the dev agent with the "refetch on 409" convention up front (the audit's only major came from it).

## Changes to existing tests

- `employees-page.test.tsx`: three new filter cases (Active, Offboarding in progress, Inactive); nothing changed or removed.
- New test helper `frontend/src/test/offboarding.ts` (the boundaries lint rule rejects test-only helpers inside the feature folder).

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | dev run: 0 warnings, 0 errors; Main re-run skipped (no backend change) |
| Backend tests | dev run: 435 / 622; Main re-run skipped (no backend change) |
| Frontend lint, type-check, tests, build | 501 |
| Browser E2E | 14 / 14 |
| Pipeline on `main` | success (run 47575738347: backend, frontend, e2e, sonar, deploy) |

## Human decisions at the gates

- Gate 2 (2026-12-06): APPROVED, including the `h1 + span` badge locator in the E2E and the shared helper in `frontend/src/test/`.
