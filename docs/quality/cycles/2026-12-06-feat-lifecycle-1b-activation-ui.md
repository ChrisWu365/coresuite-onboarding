# Quality record: Slice 06 cycle 1b (`feat/lifecycle-1b-activation-ui`)

- **Date merged**: 2026-12-06
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...`)
- **Scope**: Activation UI: "Activate" action on the employee detail page for `OnboardingInProgress` employees, the blocked-activation dialog listing `missingItems` with an override reason, inline errors, `Active` added to the H&S assign dialog's eligible statuses; unit tests and an activation E2E.
- **ACs**: AC-06.1, 06.2, 06.3, 06.4 (UI paths).

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. the 1a pipeline record) | 5 min 6 s (29 min 24 s wall, before the hand-over) | 8,164 / 48,483 / 1,396,358 | 15 |
| Sub | `frontend-dev` | Sonnet | implementation (all four gates) | 16 min 6 s | 75,968 | 29 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 0 min 38 s | 33,837 | 6 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| N1 | nit | `frontend/src/api/employee-api-error.ts:11` | Doc comment names a `409 activation_blocked` code the server does not send. | fixed (Main Session): the comment now says the 409 is recognised by the `missingItems` extension. |
| N2 | nit | `frontend/e2e/activation.spec.ts:67` | Badge located with the structural `h1 + span` selector. | not a defect: the history list can also contain the text "Active", so the badge is located by its position after the name; the selector is commented and stable for this page. |
| N3 | nit | `frontend/src/features/hr/employees/activate-employee.tsx:44` | Inline error renders in the header's button row. | not a defect: the messages are one short sentence and the test asserts they render. |

## Diff size

From `node scripts/diff-size.mjs main` (working tree, before the commit; docs count excludes this record and the plan).

| Category | Files | Lines + / − |
|---|---|---|
| production | 6 | +179 / −8 |
| tests | 3 | +235 / −4 |
| generated | 0 | +0 / −0 |
| docs | 2 | +2 / −2 |

Hand-written production files: 6 (within the limit of about 10).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 29 min 24 s | 5 min 6 s | 7 min 54 s | 16 min 24 s |

Longest Main Session tool calls:
- 1 min 29 s Gate 3: frontend gates
- 1 min 24 s Gate 4: browser E2E
- 0 min 1 s pipeline check

Speed-ups for the next cycle: None.

## Changes to existing tests

- `assign-hs-document-dialog.test.tsx`: the "ineligible employee" fixture was an `Active` employee, which became eligible; it is now an `Inactive` employee. The "not listed" and empty-state assertions still check an ineligible employee; a new test asserts an `Active` employee is listed and an `Inactive` one is not. Nothing weakened (confirmed by the auditor).

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | dev run: 0 warnings, 0 errors; Main re-run skipped (no backend change) |
| Backend tests | dev run: 435 / 590; Main re-run skipped (no backend change) |
| Frontend lint, type-check, tests, build | 476 |
| Browser E2E | 13 / 13 |
| Pipeline on `main` | success (run 47564399979: backend, frontend, e2e, sonar, deploy) |

## Human decisions at the gates

- Gate 2 (2026-12-06): APPROVED, including the deviation that a 409 is recognised as "activation blocked" by its `missingItems` extension (the server sends no code).
