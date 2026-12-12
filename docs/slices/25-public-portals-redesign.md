# Slice 25: Public candidate and H&S portals redesign

## Goal
Candidates complete onboarding and H&S induction confidently on a phone: the public portals use the design system, mobile first, and look as trustworthy as the admin side (prototypes in `docs/design/prototype/`; PRD §11).

## Scope
- Candidate portal (`/apply/$token`; `PortalWizard.dc.html`, `PortalAgreement.dc.html`, `PortalInduction.dc.html`, `PortalStates.dc.html`): wizard steps and step indicator, document uploads, agreement viewer and signature, induction document and quiz, summary, and the expired / locked / too-many-attempts / finished states.
- H&S portal (`/hs/$token`; `HsPortal.dc.html`): document list, acknowledgement and its states.
- Built on the slice 21 tokens and components, without the admin shell; `src/features/hr/portal` and `src/features/hr/hs-portal` then follow AC-21.1's colour rule too.

## Out of scope
API, schema or flow changes; new steps or fields; languages other than English.

## Acceptance Criteria

Status: **DRAFT**. Drafted at this slice's Phase 1 (Gate 1a).
