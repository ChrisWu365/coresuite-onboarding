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

Status: **DRAFT** (drafted when the slice starts, confirmed at Human Gate 1a).
