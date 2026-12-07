# Slice 10 retrospective: NZ onboarding details

- **Slice doc**: `docs/slices/10-nz-onboarding-details.md` (ACs AC-10.1–10.18)
- **Branch(es)**: `feat/10-nz-onboarding-details`
- **Delivered**: 2026-12-07 (Human Gate 2 approved, including the `public-write` budget and the `StepSaved` audit row)

## 1. Human Steering & Architectural Decisions

- **New requirements (PRD §7, `docs/NZ_ONBOARDING_COMPLIANCE_SPEC.md`)**: the human asked for a gap analysis before any code. Seven decisions were recorded in PRD §7 and amend §1-§3: e-signatures and contract generation in scope, the candidate record is the onboarding record, contracts keep a small state machine of their own (the human first asked whether it was redundant; kept because existing employees still get renewals and amendments), "Activate Worker" creates an `Active` employee, H&S locked per invite as a set, Gotenberg / OpenXml / PDFsharp / pdfjs-dist approved, no purge job. Delivered as slices 10-17.
- **Gate 1a**: preferred name from the recruiter, legal names from the candidate; each wizard step saved on the server; KiwiSaver offers 3.5 % (the default since 1 April 2026, newer than the spec's list); visa expiry required for work and student visas; health answers never block, bank format only, no minimum-wage check.
- **Gate 1b**: the human refused the proposed split into 10a / 10b (one slice, ~70 production files). API names `fullName` / `positionTitle` kept, only UI labels changed; phone limit 50 (AC-10.1 amended).
- **Main Session decisions after the audit, accepted by the human at Gate 2**: a separate public write budget (`public-write`, 120 per minute per IP) for the four step saves and submit, because workers on one factory Wi-Fi share an IP and the wizard needs ~7 requests per candidate; a `StepSaved` audit row (step name only, never a value) so a bank or IRD change after review is visible. Both go beyond the approved design.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `Candidates/Candidate.cs` | Legacy `Submit(CandidateSubmission)` kept only for tests: a second path to `Submitted` that skips the AC-10.7 completeness check | fixed (overload and record removed; tests fill through the step methods) |
| should-fix | public portal, admin candidate, document download | No `Cache-Control: no-store` although responses now carry IRD, bank, health and visa data | fixed (`[NoStore]` on both controller bases, plus `nosniff`; `CandidateNoStoreTests`) |
| should-fix | `PublicRateLimiting.cs` | 30 lookups per minute per IP: about 4 candidates on one NAT exhaust it mid-wizard | fixed (separate `public-write` policy, 120 per minute; GETs and probes keep 30) |
| should-fix | `CandidateAdminUploadTests` | Reached `Submitted` via `MoveToAsync`; expected audit list lost an entry | fixed (HTTP submit, exact list) |
| should-fix | `CandidatePortalSecurityTests`, `CandidatePortalFlowTests` | `Assert.Single` relaxed to `Contains` | fixed (exact counts, ownership of every id) |
| should-fix | deleted `portal-form.test.tsx` | 429 on save / submit / upload and the candidate type list lost their UI tests | fixed (tests re-added) |
| should-fix | `shared/onboarding-summary.tsx`, `onboarding-labels.ts` | Hand-written API payload shapes | fixed (derived from the generated schema) |
| should-fix | `shared/document-upload-form.tsx` | Admin upload offered Right to work proof as PDF only; the backend accepts JPEG / PNG | fixed (per-type file rules) |
| should-fix | lock tests | Mutation evidence missing | fixed (re-run: removing the lock fails 4 step-save, 3 upload and 3 submit tests) |
| should-fix | `PortalStepSaver.cs` | Step saves were not audited | fixed (`StepSaved` audit row) |
| should-fix | `NzIrdNumberTests` | Property tests had no independent oracle | fixed (independent reference implementation, 20,000 comparisons) |
| nit | `Candidate.Onboarding.cs` | A visa that lapsed after its step was saved was not rechecked on submit | fixed (submit and `completedSteps` recheck against the NZ day) |
| nit | `OnboardingProgress.cs`, `SubmitCandidate.cs` | Response record in a file named for another type; completeness evaluated twice | fixed |
| nit | `portal/step-shell.tsx`, `candidates/candidate-form-sheet.tsx` | Two near-identical `TextField` components | deferred → next slice that touches either form (§3) |

Red-line notes for the human: `CandidatePortalFlowTests.Submitting_without_any_document_works` was deleted because it asserted the opposite of the confirmed AC-10.10 (proof now required); it is replaced by `Every_step_saved_but_no_proof_names_the_document`. The old submit-validation tests moved to `CandidateIdentityStepTests` with the same data rows. E2E history counts grew because of the `StepSaved` rows (apply 9 → 17, candidates 10 → 14); the expected lists name every row.

## 3. Drift & Tech Debt Watch

- **Duplicate `TextField`** (portal step shell and candidate form sheet): promote to `features/hr/shared/` in the next slice that touches either form.
- **Write budget**: invalid-token probes on the PUT / submit routes now get 120 per minute instead of 30 (GET probes stay at 30). Revisit if logs show token probing; tokens are 32 random bytes, so guessing is not practical.
- **`Candidate.cs` near the 250-line limit**: new candidate behaviour (slice 13 status machine) goes into partial files.
- **Health data**: declarations are encrypted but shown in full to every admin; if non-HR admin roles are ever added, restrict them.
- **Local line endings**: `dotnet ef` writes CRLF migration files on Windows; `.gitattributes` normalises them on commit.

## 4. Time & Token Usage

```text
Session 08a5aaac-4c81-44ac-b04e-bcabfc5bbdc8  2026-12-06 11:09Z → 2026-12-07 01:46Z (wall 14 h 36 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, fix/09-domain-guard, feat/10-nz-onboarding-details
  Models: claude-opus-5-5
  Active 28 min 29 s | 94 requests | 80 tool calls | output 77,361 | fresh input 357,844 | cache read 13,840,173
  Wall split: active 28 min 29 s | waiting on the human 11 h 48 min | waiting on background work 2 h 19 min
  Time per tool: AskUserQuestion 1× 2 h 14 min | Bash 65× 14 min 4 s | Agent 8× 0 min 16 s | Edit 3× 0 min 2 s | Read 1× 0 min 1 s | SendMessage 1× 0 min 0 s
      2 h 14 min  AskUserQuestion: (no description)
      5 min 35 s  Bash: Gate 2: backend test suite
      2 min 14 s  Bash: Gate 4: browser E2E against the real stack
      1 min 55 s  Bash: Update history counts and rerun E2E
      1 min 52 s  Bash: Gate 3: frontend lint, types, tests, build
```

The same Main Session also covered the Slice 09 domain-guard fix and the NZ spec gap analysis before Slice 10 started.

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `Explore` | inherited | gap analysis, backend | 3 min 25 s | 115,170 | 14 |
| `Explore` | inherited | gap analysis, frontend | 1 min 6 s | 56,158 | 9 |
| `backend-dev` | sonnet | implementation | 48 min 7 s | 332,008 | 115 |
| `frontend-dev` | sonnet | implementation | 37 min 37 s | 225,866 | 93 |
| `code-auditor` | sonnet | audit | 6 min 23 s | 191,522 | 36 |
| `backend-dev` | sonnet | audit fixes (fresh context) | 32 min 24 s | 215,177 | 85 |
| `frontend-dev` | sonnet | audit fixes (fresh context) | 6 min 26 s | 59,704 | 19 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 5 | +2845 / −119 |
| tests | 76 | +4244 / −752 |
| docs | 12 | +294 / −4 |
| production | 71 | +2185 / −307 |

Hand-written production files: 71 (+2185 / −307)
```
