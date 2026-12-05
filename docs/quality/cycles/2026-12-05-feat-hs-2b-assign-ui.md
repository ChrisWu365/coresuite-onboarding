# Quality record: Slice 05 cycle 2b (`feat/hs-2b-assign-ui`)

- **Date merged**: 2026-12-05
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-slice-05-hs.md`)
- **Scope**: backend `GET /api/admin/employees/{id}/hs-acknowledgements` (every row of the employee, computed `isSuperseded`, ordered title / document / version descending); frontend pending / acknowledged counts on the H&S list and detail, assign dialog (selected eligible employees or all, 500 cap, result summary, 409 messages, "Select all listed"), H&S section on the employee page with Pending / Acknowledged / Superseded badges. No migration.
- **ACs**: AC-05.6 / 05.8 (UI), 05.16 (new endpoint), 05.17, 05.18 (counts in UI), 05.20 (admin "Superseded" display).

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole session (incl. the generated-files rule before the cycle, Gate 1b, re-run gates, hand-over) | 9 min 44 s (1 h 13 min) before the hand-over | 28,277 / 88,551 / 4,231,826 | 43 |
| Sub | `backend-dev` | Sonnet | implementation | 6 min 8 s | 57,011 | 35 |
| Sub | `frontend-dev` | Sonnet | implementation + E2E | 10 min 41 s | 72,782 | 19 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 48 s | 47,366 | 6 |
| Sub | `backend-dev` | Sonnet | fix F1 (resumed) | 6 min 51 s | 61,002 | 5 |
| Sub | `frontend-dev` | Sonnet | fix F2, F4-F6 + E2E (resumed) | 6 min 14 s | 84,034 | 7 |

Main Session tokens are output / fresh input / cache read (`node scripts/session-usage.mjs 7b426f49`).

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | major | `ListEmployeeHsAcknowledgements.cs` (`OrderBy`) | titles are not unique, so ordering by title, version, id interleaved two same-titled documents' versions | fixed (backend-dev: order title, document id, version descending, id; new test `Two_documents_with_the_same_title_are_grouped_per_document_with_versions_descending`) |
| F2 | minor | `assign-hs-document-dialog.test.tsx` (500-cap test) | needed a 30 s timeout: 501 clicks plus a role query over ~500 checkboxes, flaky on CI; `eligible` re-filtered on every toggle | fixed (frontend-dev: pure `exceedsLimit` tested directly, "Select all listed" reaches the cap in one click (0.4 s), timeout removed, `useMemo`) |
| F3 | minor | `assign-hs-document-dialog.tsx:33` | all employees are loaded and filtered on the client instead of the server-side status filter | not a defect: it reuses the employees page's cached list (`employeeListKey()`) and keeps the eligible set in one frontend constant that will hold two statuses in Slice 06 (the server filter takes one); large workforces use "All" |
| F4 | minor | `assign-hs-document-dialog.tsx` (invalidation) | hard-coded copy of the employee acknowledgements key; refresh also after 400 field errors | fixed (frontend-dev: exported `employeeHsAcknowledgementsPrefix`; refresh after a failure only on 409) |
| F5 | minor | `employee-detail-page.test.tsx`, `src/test/employees.tsx` | shared mock returned the employee detail for every URL, so the new section was silently unexercised | fixed (frontend-dev: nested lists return `[]`; new AC-05.17 empty-state test on the employee page) |
| F6 | nit | `assign-hs-document-dialog.test.tsx` | `employee_not_eligible` / `hs_assignment_conflict` messages untested | fixed (frontend-dev: two tests) |

## Diff size

| Category | Files | Lines + / − |
|---|---|---|
| production | 12 | +394 / −3 |
| tests | 7 | +420 / −1 |
| generated | 2 | +289 / −0 |
| docs | 7 | +37 / −7 (before the hand-over docs) |

Hand-written production files: 11 (3 backend, 8 frontend), one over the limit of about 10; `scripts/diff-size.mjs` reports 12 because it counts the test fixture `hs-document-fixtures.ts` as production. The category includes the process edits made before the cycle (`AGENTS.md` §6 generated-files rule, `code-auditor.md`, `frontend-dev.md`).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 13 min | 9 min 44 s | 30 min 8 s | 33 min 36 s |

Figures before the hand-over; the session also covered the generated-files rule discussion before the cycle.

Longest Main Session tool calls:
- 3 min 1 s: backend tests (Main Session re-run)
- 1 min 26 s: frontend gates (Main Session re-run)

Speed-ups for the next cycle:
- Brief the dev agents that test helpers must not depend on hundreds of DOM interactions (use pure helpers or one bulk control): the cap test cost a fix round and a second E2E run (about 6 min).
- Backend and frontend fix rounds ran one after another to keep the test suites from running in parallel; that is the rule, so no change.

## Changes to existing tests

- `frontend/src/test/employees.tsx`: `serveEmployeeDetail` returns the detail only for `/api/admin/employees/{id}`, `[]` for nested lists (no assertion removed).
- `employee-detail-page.test.tsx`: new AC-05.17 empty-state test.
- `hs-documents-page.test.tsx`, `hs-document-detail-page.test.tsx`: counts, Assign enabled / disabled, dialog opens.
- `hs-document-fixtures.ts`: `acknowledgementOf` helper.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 407 / 493 |
| Frontend lint, type-check, tests, build | 417 |
| Browser E2E | passed (`node scripts/e2e.mjs`, run by frontend-dev after the build and after the fixes; no new journey this cycle) |
| Pipeline on `main` | success ([run 47501989021](https://github.com/ChrisWu365/human-resource-management/actions/runs/47501989021): backend, frontend, sonar, e2e, deploy) |

## Human decisions at the gates

- Gate 1b (2026-12-05): APPROVED all three recommendations: the dialog lists only eligible employees by one frontend constant mirroring the backend set; the employee H&S section shows every row; the 500 cap message and result summary are UI of existing ACs.
- Gate 2 (2026-12-05): APPROVED, including the "Select all listed" checkbox added during the fixes (recorded as UI of AC-05.6) and the 11-file overrun.
