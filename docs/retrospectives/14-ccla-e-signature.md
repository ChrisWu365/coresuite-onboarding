# Slice 14 retrospective: CCLA e-signature

- **Slice doc**: `docs/slices/14-ccla-e-signature.md` (ACs AC-14.1–14.13)
- **Branch(es)**: `feat/14-ccla-e-signature`
- **Delivered**: 2026-12-08 (Human Gate 2 approved)

First slice run under the contract-freeze + parallel `backend-dev` / `frontend-dev` flow (AGENTS.md §4, 2026-12-08). The frozen `openapi.json` hash (`20feafa…`) held through Phase 3 and both fix runs: no contract change was needed.

## 1. Human Steering & Architectural Decisions

- **Signature placement** (Gate 1a): signature image on an appended Certificate of Completion page plus a footer stamp on every agreement page, chosen over a fixed spot on the last page (overlaps template text) and a new `{{signature}}` merge tag (changes Slice 12 rules).
- **Typed signature must match the legal full name** (case and extra spaces ignored), chosen over accepting any text.
- **Signed-copy email failure**: portal notice + download only, no admin resend; Slice 16's completion email attaches the agreement again.
- **Interim Convert also accepts `ContractSigned`** (AC-14.11), so signed candidates are not stuck until slices 16/17.
- **Font** (Gate 1b): embedded Liberation Sans (OFL) with a PDFsharp font resolver, chosen over rendering the certificate through Gotenberg's Chromium route (second network call and failure mode inside signing). IP and user agent stored in plain text (audit evidence), not through `ProtectedFields`. Hand-written canvas signature pad, no npm package.
- **PDFsharp licence**: `backend-dev` found that PDFsharp 6.5.0 is `AGPL-3.0-only` (verified in the nuspec) and throws without a licence key; pinned 6.2.4, the latest MIT release. Future upgrades must check the licence, not just the version.
- **Accepted by the human at Gate 2 (2026-12-08)**: `System.Security.Cryptography.Pkcs` 10.0.15 pinned centrally and referenced from the Hr csproj, because PDFsharp's transitive 8.0.1 has advisories (NU1902 / NU1903) that fail `-warnaserror`.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `SignAgreement/SignAgreementHandler.cs:48` | New `FOR UPDATE` on the candidate's contracts had no lock test | fixed: replaced by a plain read; every writer of an unassigned candidate contract already holds the candidate row lock (comment in the handler); the candidate-lock mutation (FOR UPDATE → FOR SHARE) fails both lock tests |
| should-fix | `SignAgreementHandler.cs` `TrySendCopyAsync` | Post-commit email used the request token; a disconnect after commit skipped the email and hid `emailSent=false` | fixed: `CancellationToken.None`, catch unfiltered (no test: cancelling exactly after the commit is not reachable without a contrived hook) |
| should-fix | `CandidatePortalController.cs` / `CertificatePage.cs` | Certificate printed the untruncated user agent while the row kept 512 chars; a multi-KB UA pushed the signature off the page | fixed: IP and UA normalised once before sealing and the row (`SigningClient.Describe`, `unknown`, mapped IPv4); certificate caps the UA too; tests with 8–11 KB UAs |
| should-fix | `SignatureRulesTests.cs` | PNG decompression and size limits untested | fixed: five invalid-PNG cases; writing them exposed filter bytes > 4 read as "none", now refused |
| should-fix | `portal-agreement.test.tsx:90` | Modified AC-13.18 test dropped the download-click expiry path | fixed: click scenario restored, on-mount test kept |
| should-fix | `agreement-viewer.tsx`, `pdf-render.ts` | Every page drawn at uncapped DPR, canvases never released (iOS memory) | fixed: DPR cap 2, IntersectionObserver lazy pages, `page.cleanup()`, canvases zeroed on unmount / retry |
| nit | `SignatureRules.cs` | A PNG PDFsharp rejects gave 500 | fixed: loaded with `XImage.FromStream` before any write → 400 (no failing-case PNG could be built) |
| nit | `SignatureImage.Unfilter` | Per-row copies (~32 MB worst case) | fixed: single buffer |
| nit | `agreement-viewer.tsx` | Unsigned PDF fetched twice | fixed: viewer blob reused by the download |
| nit | `AgreementSealer.cs` | `AddPage(imported)` may drop links / form fields | not a defect: converter-made, docx-derived agreement; documented in a comment |

Found by the Main Session before the audit: the history label keyed `ContractSigned` while the candidate audit row is `AgreementSigned` (fixed). Found at gate 2: two existing tests encoded pre-slice behaviour (`EmployeeConversionTests` refused Convert from `ContractSigned`; `FieldEncryptionBindingTests` did not list the new computed `Candidate.LegalFullName`), both updated to the confirmed ACs, no assertion removed.

## 3. Drift & Tech Debt Watch

- **Test-first slipped**: `backend-dev` wrote the sealer and handler before their tests (only the lock tests were seen failing). Revisit if the next slice's report shows the same; consider asking for the red run output in the brief.
- **Sub-agents ran out of weekly quota mid-Phase 3** (Sonnet, 2026-12-08); resumed after the reset with `SendMessage`, context intact. Nothing lost, but a slice can stall for hours on it.
- **Agent-written files have CRLF working-tree line endings** (git normalises them on commit). Harmless now; revisit if a diff ever shows whole-file churn.
- **PDFsharp is held at 6.2.4** (last MIT). Any upgrade needs a licence check; the Pkcs pin can go once PDFsharp drops or raises that dependency.
- `PortalTestKit` still sets `ReadyForActivation` / `Active` by reflection (slices 16 / 17); `ContractSigned` now uses the real trigger.

## 4. Time & Token Usage

```text
Session 00b87e02-0b5d-48ba-ad17-802db945a224  2026-12-07 20:51Z → 2026-12-07 23:07Z (wall 2 h 16 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: feat/14-ccla-e-signature
  Models: claude-opus-5-5
  Active 26 min 32 s | 45 requests | 37 tool calls | output 34,946 | fresh input 127,389 | cache read 5,237,502
```

(Snapshot taken before the retrospective was written; the gate runs are included.)

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | sonnet | contract freeze | 6 min 35 s | 87,046 | 23 |
| `backend-dev` | sonnet | implementation (stopped on quota, then resumed) | 7 min 5 s (resumed run) | 245,389 | 12 (resumed run) |
| `backend-dev` | sonnet | audit fix run | 6 min 42 s | 264,217 | 8 |
| `frontend-dev` | sonnet | implementation (stopped on quota, then resumed) | 3 min 25 s (resumed run) | 107,318 | 4 (resumed run) |
| `frontend-dev` | sonnet | audit fix run | 2 min 52 s | 117,458 | 4 |
| `code-auditor` | sonnet | audit | 4 min 10 s | 128,088 | 19 |

The harness reported no usage for the runs that stopped on the quota limit.

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 6 | +2494 / −7 |
| tests | 28 | +1723 / −28 |
| docs | 5 | +67 / −23 |
| production | 46 | +1636 / −21 |

Hand-written production files: 46 (+1636 / −21)
```
