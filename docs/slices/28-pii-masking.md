# Slice 28: Masking personal details on admin pages

## Goal
Personal details on the admin candidate and employee pages follow three display levels (PRD §13; human, 2026-12-15): L1 visible, L2 partly masked, L3 hidden with only its completion status. HR reveals L2 and L3 on purpose, card by card, so the daily work stays one click away.

## Scope
- Frontend only: pure masking helpers in `features/hr/shared/` and one shared Show / Hide toggle.
- Candidate detail: onboarding summary (identity, right to work, tax and bank, health declarations), the health follow-up alert, the Signature card.
- Employee detail: Personal details and Payroll & right to work.

## Out of scope
Database values, business logic, API behaviour and access control (human, 2026-12-15); server-side masking with an audited reveal (the root-cause option, not chosen); the candidate's own portal (review step and finished summary, AC-11.12 unchanged); edit sheets (they show the values they edit); list pages; uploaded files and PDFs, including their file names.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-15: L1 / L2 / L3 display rules, UI only; Gate 1b: permanent, not demo-only; health details have their own Show; signer IP is L2). Supersedes AC-10.16's "IRD and bank account are shown in full": they are shown in full after Show.

### Levels
- **AC-28.1** L1 stays as it is: names (legal and emergency contact), emails, mobile and emergency phone, job role, pay rate, sites, work history, tax code, KiwiSaver, right-to-work status.
- **AC-28.2** L2 is partly masked; only digits or parts named here stay visible, separators stay:
  - IRD number: last 3 digits (`49-091-850` → `••-•••-850`).
  - Bank account: last 4 digits (`12-3456-7890123-00` → `••-••••-•••••23-00`).
  - Date of birth and visa expiry date: year only (`•• ••• 1990`); an expired visa keeps its red "Expired" badge.
  - Address: only the part after the last comma (`1 Queen Street, Auckland` → `•••, Auckland`); no comma → `•••`.
  - Signer IP address: first two IPv4 parts (`203.0.•••.•••`) or first IPv6 group (`2001:•••`); user agent: first word then `•••`.
- **AC-28.3** L3 health declarations are hidden: the group shows one status line instead of the questions and answers: "Completed" or "Completed · 2 answers need follow-up" (or "Not provided"). The follow-up alert keeps its count and "Check them before you approve" but does not name the topics while hidden.
- **AC-28.4** An empty value still reads "Not provided"; a value too short for its rule is fully masked, never shown in full.

### Reveal
- **AC-28.5** Each card or group holding L2 or L3 values has one ghost "Show" button with an eye icon (accessible name names it: "Show tax and bank details"); it reveals only that card and becomes "Hide". L3 health has its own button, separate from the L2 groups.
- **AC-28.6** Revealing the health declarations also names the follow-up topics in the alert again.
- **AC-28.7** Leaving the page or reloading masks everything again; nothing is stored or sent to the server. Masked text is real text (copyable, read by screen readers as shown).

### Unchanged
- **AC-28.8** The candidate portal's review step shows the candidate's own entries in full; the finished summary stays masked by the server (AC-11.12). Edit sheets show the values they edit. The API returns the same data as before.
- **AC-28.9** Browser: an admin opens a submitted candidate, sees IRD and bank account masked and the health group as a status line, presses Show on Tax and bank and sees them in full.
