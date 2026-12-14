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

Status: **CONFIRMED** (Human Gate 1a, 2026-12-08: interim Convert removed; newer H&S versions get Pending rows + link email; expired visa blocks activation; the payroll fields are copied to the employee).

### Queue and verification
- **AC-17.1** Given candidates in `ReadyForActivation`, when an admin opens the dashboard, then a "Ready for activation" panel shows their count and one row per candidate (name, induction signed date, oldest first) linking to the candidate page; with none, it shows an empty state. The candidates list keeps its `ReadyForActivation` status filter.
- **AC-17.2** Given a `ReadyForActivation` candidate, when an admin opens it, then the page shows what HR verifies: the right-to-work details and proof documents (an expired visa highlighted as in AC-10.16), IRD number, tax code, KiwiSaver, bank account, the signed agreement PDF and the H&S acknowledgement PDF, plus an "Activate worker" action with a confirmation dialog. No other status offers it.

### Activate Worker
- **AC-17.3** Given a `ReadyForActivation` candidate, when an admin confirms "Activate worker" (`POST /api/admin/candidates/{id}/activate`), then in one transaction: an employee is created directly as `Active` (never `OnboardingInProgress`) with the candidate's name, email, position, the six profile fields, the start date and the payroll and right-to-work details (IRD number, tax code, KiwiSaver, bank account, work-rights status, visa expiry date; encrypted at rest as on the candidate); every candidate document (uploads, signed agreement PDF, H&S acknowledgement PDF) moves to the employee; the signed agreement moves as `Signed` with its signature record; the candidate becomes `Active` with the employee linked; the answer is 200 with the employee.
- **AC-17.4** The onboarding H&S results become employee rows: for every locked H&S version the candidate completed, the employee gets an `Acknowledged` acknowledgement for that document and version, acknowledged at the candidate's completion time, by no user (self-service). These versions are never asked again through the employee H&S link flow.
- **AC-17.5** Given a locked H&S document got a newer current version after the invite, or a new active mandatory document exists, when the worker is activated, then the employee gets a `Pending` row for each such current version and one H&S link email is queued in the same transaction (the existing employee flow, unchanged).
- **AC-17.6** History: the candidate history records `Activated` naming the employee; the employee history records its creation as activated; the agreement records its hand-over; the dashboard activity feed shows the activation as the latest event.
- **AC-17.7** Idempotent: given a candidate that already has an employee (activated, or converted by the interim Convert), a second activation answers 200 with the same employee and changes nothing (no new rows, no audit entries). Two simultaneous activations create exactly one employee.
- **AC-17.8** Given a candidate in any other status, activation answers 409 and changes nothing.
- **AC-17.9** Given the candidate's visa expiry date is before today (NZ), activation answers 409 `right_to_work_expired` and changes nothing.
- **AC-17.10** Given an employee with the candidate's email already exists, activation answers 409 `employee_email_taken` and changes nothing. *(Superseded in part by AC-26.4, slice 26: only an employed employee blocks; a former one is linked as the rehire's previous record.)*
- **AC-17.11** Not signed in 401; unknown candidate 404.

### Replacing the interim Convert
- **AC-17.12** The interim "Convert to employee" endpoint and button are removed; activation is the only path from a candidate to an employee.
- **AC-17.13** The employee activation of Slice 06 (`OnboardingInProgress` employee -> `Active` with readiness checks and override, AC-06.1-AC-06.5), its endpoint, button, readiness evaluation and the dashboard onboarding panel are removed (human, Gate 1b 2026-12-08: production holds no `OnboardingInProgress` employees that matter). Such rows, if any, can still be offboarded.

### Dashboard and pages after activation
- **AC-17.14** The dashboard review queue stays `PendingReview`; the onboarding panel is gone (AC-17.13); the "Ready for activation" panel (AC-17.1) takes its place.
- **AC-17.15** After activation the candidate page shows "Activated" with a link to the employee; the employee page shows `Active`, the signed contract, the moved documents and the `Acknowledged` H&S rows.

### E2E
- **AC-17.15a** The employee page shows the copied payroll and right-to-work details the same way the candidate page shows them (AC-10.16), read-only (editing is out of scope, human Gate 1b).
- **AC-17.16** A candidate completes the portal (details, signature, induction); the admin finds them in the "Ready for activation" panel, activates them, and lands on an `Active` employee with a signed contract and acknowledged H&S.
