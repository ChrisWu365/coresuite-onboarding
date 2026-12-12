# Slice 22: People redesign: employees and candidates

## Goal
HR admins find a worker or candidate quickly and see at a glance where they stand and what to do next: the employees and candidates lists and detail pages follow the approved prototypes (`docs/design/prototype/`; PRD §11).

## Scope
- Employees list (`Main.dc.html`): status tabs with counts (Current, Active, Onboarding, Offboarding, Inactive) replacing the filter pills, search and site filter in the same bar, compact rows with avatar initials, sites as chips and "Not assigned" highlighted.
- Employee detail (`EmployeeDetail.dc.html`): no tabs. Header with identity, status, position, start date, phone, email, sites, the candidate-record link and the actions (Start / Complete offboarding, Edit profile); a warning alert when something is outstanding; assignments, contracts, H&S documents and documents in the main column; personal details, emergency contact, payroll and right to work, and history (latest three, "Show all") in the side column.
- Candidates list (`Candidates.dc.html`): status tabs with counts, search, the add-candidate sheet in sections with its "Candidate created" result (`NewCandidate.dc.html`).
- Edit profile sheet (`EditProfile.dc.html`): the ten fields in three sections (Employment, Personal details, Emergency contact), "(optional)" in optional labels.
- Candidate detail (`CandidateDetail.dc.html`): header with identity, status and the next action for the current status, onboarding progress, submission link panel, submitted details with follow-up highlights, agreement, signature, induction, documents and history.
- Built on the slice 21 components; every existing action, dialog, sheet and state keeps its behaviour.

## Out of scope
API, schema or workflow changes (status counts are computed from the lists the pages already load); pagination; new actions; masking IRD number or bank account (shown in full today, AC-10.16).

## Acceptance Criteria

Status: **DRAFT**. Drafted at this slice's Phase 1 (Gate 1a).
