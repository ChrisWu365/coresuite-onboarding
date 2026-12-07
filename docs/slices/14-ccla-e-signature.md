# Slice 14: CCLA E-Signature

## Goal
The candidate signs the employment agreement electronically with a legally defensible audit trail (PRD §7, spec Phase 5 steps 2-4).

## Scope
- Explicit consent checkbox (unchecked by default), drawn (canvas) or typed signature, "Sign Agreement".
- Sealing: signature stamped onto the PDF and a "Certificate of Completion" page appended (signed-at in UTC and NZ time, IP address, user agent, consent, document SHA-256 of the unsigned draft); the final PDF's SHA-256 stored; `contract_signatures` table; status `ContractSigned`.
- The signed copy is emailed to the worker.
- `pdfjs-dist` for in-page rendering on phones; PDFsharp for stamping.

## Out of scope
Third-party signing services; signing by HR (countersignature); H&S declaration signature (slice 16).

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-08, Human Gate 1a; all recommended defaults accepted).

Gate 1a decisions: the signature image goes on the Certificate of Completion page and every agreement page gets a footer stamp (no `{{signature}}` tag, no fixed spot on the last page); a typed signature must match the legal full name (case and extra spaces ignored); a failed signed-copy email has no resend button (portal notice + download; Slice 16's completion email attaches the agreement again); the interim Convert also accepts `ContractSigned`.

"The portal" is the candidate's magic link; "the agreement" is the candidate's generated contract (`Sent`, from Slice 13).

### Signing
- **AC-14.1** Given a `ContractReady` candidate with a working link, when they open step 2, then the agreement PDF is rendered in the page (readable on a phone), "Download unsigned draft" still works, the consent checkbox ("I consent to receiving and signing this Individual Employment Agreement electronically under the Contract and Commercial Law Act 2017.") is unchecked, and "Sign Agreement" is disabled until consent is ticked and a signature is given.
- **AC-14.2** Given consent and either a drawn signature (canvas) or a typed signature, when the candidate clicks "Sign Agreement", then in one transaction: a sealed PDF is stored as the signed agreement (every agreement page stamped with a footer "Signed electronically by <legal name> on <NZ date>, see Certificate of Completion", and a final "Certificate of Completion" page carrying the signature image), a `contract_signatures` row is written (signed-at UTC, NZ local time, IP address, user agent, consent = true, method drawn / typed, typed name, SHA-256 of the unsigned PDF, SHA-256 of the sealed PDF), the contract becomes `Signed` (signed document and time set), the candidate becomes `ContractSigned`, and audit rows are written for the contract and the status change.
- **AC-14.3** The Certificate of Completion shows: agreement title, signer's legal full name, email, signed-at in UTC and in NZ time (NZST / NZDT), IP address, user agent, consent statement and "consent given", signature method, the signature image, the unsigned PDF's SHA-256 and the contract id.
- **AC-14.4** Given the sealed PDF's stored SHA-256, when anyone recomputes the hash of the downloaded signed PDF, then it matches (tamper evidence; the admin detail shows the hash).
- **AC-14.5** Validation (400, nothing changed): consent not given; neither or both signature kinds; a drawn signature that is not a PNG, is empty / blank, or larger than 500 KB; a typed signature that is empty, longer than 200 characters, or does not match the legal full name (case and extra spaces ignored).
- **AC-14.6** Refusals: unknown token 404; rejected 403 `closed`; expired link 403 `expired` (resend works as Slice 11); any status other than `ContractReady` 403 `no_agreement` (so a second signing is refused); two concurrent sign requests: one signs, the other is refused and no second signature or file exists (row lock). Rate limit: `public-write`.
- **AC-14.7** Given a sealing failure (the PDF cannot be read or stamped), when the candidate signs, then 5xx and nothing changed (still `ContractReady`, contract `Sent`, no signature row, no stored file); signing again works.

### Copy delivery
- **AC-14.8** After the signing commits, the signed PDF is emailed to the candidate as an attachment, with a new editable email template "Agreement signed" (predefined wording, preview, reset; Slice 08 rules). An email failure does not undo the signing: the response says the email was not sent and the portal shows a notice with the download.

### After signing
- **AC-14.9** Given a `ContractSigned` candidate, when they open the portal, then they see the read-only summary ("Your agreement is signed") with "Download signed agreement"; edits and step 2 are refused (403 `locked` / `no_agreement`). Only their own signed agreement can be downloaded through the portal.
- **AC-14.10** The admin candidate detail and history show `ContractSigned`, the signature details (signed-at UTC and NZ, IP, user agent, method, both hashes) and an admin download of the signed PDF; the candidate list filter includes `ContractSigned`.
- **AC-14.11** Given a `ContractSigned` candidate, when the admin converts it, then the employee is created as in AC-13.23 and the agreement moves to the employee as a `Signed` contract with its signed PDF; converting a `ContractReady` candidate still works as in AC-13.23.
- **AC-14.12** Admin endpoints: not signed in 401; unknown candidate 404.

### E2E
- **AC-14.13** E2E: an admin invites with review off, the candidate completes step 1, ticks consent, draws a signature, signs, sees the signed summary and downloads the signed agreement; the admin sees `ContractSigned` and the signature details.
