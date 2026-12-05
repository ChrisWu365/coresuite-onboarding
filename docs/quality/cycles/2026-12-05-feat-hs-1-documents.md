# Quality record: Slice 05 cycle 1 (`feat/hs-1-documents`)

- **Date merged**: 2026-12-05
- **Plan**: `.ai/current-plan.md` (archived later as `docs/plans/...-slice-05-hs.md`)
- **Scope**: H&S documents and versions: tables `hs_documents` / `hs_document_versions`, upload v1, publish a new version under a row lock, deactivate / reactivate, list and detail endpoints; admin list page, detail page with version history, upload / publish dialogs, nav entry.
- **ACs**: AC-05.1, 05.2, 05.3, 05.4, 05.16 (these endpoints), 05.18 (without counts), 05.19 (publish part).

## Agent runs

| Role | Agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|---|
| Main | orchestrator | `claude-opus-5-5` | whole cycle (incl. Slice 05 Phase 1) | 13 min 38 s (1 h 3 min) | 27,979 / 91,343 / 4,179,698 | 33 |
| Sub | `backend-dev` | Sonnet | implementation | 19 min 29 s | 166,378 | 53 |
| Sub | `frontend-dev` | Sonnet | implementation | 5 min 24 s | 72,749 | 17 |
| Sub | `code-auditor` | Sonnet | audit (read only, no suites) | 1 min 38 s | 69,985 | 11 |

## Audit findings

| ID | Severity | Location | Finding | Resolution |
|---|---|---|---|---|
| F1 | should-fix | `frontend/src/features/hr/hs-documents/*.test.tsx` | AC tags did not match the ACs (validation tagged 05.2, detail 05.4, download 05.16, publish success 05.3) | fixed (Main Session: retagged, publish dialog tests split into AC-05.2 / AC-05.3) |
| F2 | should-fix | `backend/tests/CoreSuite.IntegrationTests/HsDocumentUploadTests.cs:122` | 404 publish did not assert that no file is stored | fixed (Main Session: stored-files assertion added) |
| F3 | nit | `backend/tests/CoreSuite.UnitTests/HsDocumentTests.cs:124` | guard test without AC trait | fixed (Main Session: `AC-05.2`) |
| F4 | nit | `frontend/src/features/hr/hs-documents/hs-document-fixtures.ts:3` | fixture used document type 8 / `HsDocument` instead of 5 / `HsDocs` | fixed (Main Session) |
| F5 | nit | `HsDocumentConcurrencyTests.cs` | lock-test mutation evidence not visible in the diff | fixed (recorded here): `backend-dev` removed ` FOR UPDATE` from `LockHsDocumentByIdAsync`; the publish and deactivate lock tests and the simultaneous-publish test failed, then the lock was restored |

## Diff size

| Category | Files | Lines + / − |
|---|---|---|
| production | 28 | +1168 / −2 |
| tests | 11 | +1217 / −2 |
| generated | 6 | +2231 / −0 |
| docs | 6 | +43 / −6 |

Hand-written production files: 28 (over the limit of about 10). Gate 1b planned "separate backend and frontend delegations" in one cycle instead of splitting the cycle; the backend uses one folder per endpoint (13 small files, all under 120 lines). Cycles 2 and 3 are split into backend and frontend review cycles (see the plan).

## Time

| Wall | Main active | Waiting on the human | Waiting on background work (sub-agents, pipeline) |
|---|---|---|---|
| 1 h 3 min | 13 min 38 s | 23 min 11 s | 26 min 32 s |

Longest Main Session tool calls:
- 3 min 11 s: re-run backend build and tests with audit fixes
- 1 min 41 s: browser E2E gate
- 1 min 26 s: frontend gates

Speed-ups for the next cycle:
- Start the Main Session backend re-run only after the audit fixes are applied: this cycle ran it once during the audit and again after the fixes (about 3 min saved; same gates, run once on the final code).

## Changes to existing tests

- `frontend/src/components/layout/app-shell.test.tsx`: "H&S Docs" moved from the disabled-items list to the expected links (`['H&S documents', '/hs-documents']`), since the entry is now a working link. No assertion was removed.

## Gates

| Gate | Result |
|---|---|
| Backend build `-warnaserror` | 0 warnings, 0 errors |
| Backend tests | 401 / 465 |
| Frontend lint, type-check, tests, build | 396 |
| Browser E2E | passed (`node scripts/e2e.mjs`; no new journey this cycle) |
| Pipeline on `main` | merge run 47485418080: success (backend, frontend, e2e, sonar, deploy) |

## Human decisions at the gates

- Gate 1b (2026-12-05): APPROVED all three recommended defaults: eligibility by allowed-status set with Slice 06 adding the excluded-status tests; new AC-05.19 (deactivate / reactivate); new AC-05.20 (superseded pending rows).
- Gate 2 (2026-12-05): APPROVED, including the 28-file overrun and the proposed backend / frontend split of cycles 2 and 3.
