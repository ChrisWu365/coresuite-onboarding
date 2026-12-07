# Slice 17: Activation Queue

## Goal
HR verifies finished onboardings and activates the worker in one step (PRD §7 decision 4, spec Phase 7).

## Scope
- A `ReadyForActivation` queue showing the right-to-work proof, IRD, bank and the signed PDFs.
- "Activate Worker": creates the employee already `Active`, moves documents and contracts, records the onboarding H&S results as `Acknowledged` rows; idempotent; candidate status `Active`.
- Dashboard queue counts follow the new statuses.

## Out of scope
Changes to offboarding; the existing employee H&S link flow (unchanged).

## Acceptance Criteria

Status: **DRAFT** (drafted when the slice starts, confirmed at Human Gate 1a).
