# Slice 10: NZ Onboarding Details

## Goal
Collect everything NZ payroll and a food-manufacturing site need from a candidate, on a phone, through the existing magic link: invite details from the recruiter, then a mobile-first multi-step wizard for the candidate (PRD §7, spec Phase 1 and Phase 3).

## Scope
- **Recruiter invite**: preferred name, email, mobile phone (optional), job role (today's position title), pay rate (NZD per hour). Existing create / link / email behaviour unchanged otherwise.
- **Candidate portal as a wizard** (`/apply/{token}`), each step saved on the server when the candidate presses Next, so an interrupted candidate resumes where they stopped:
  1. Identity: legal first, middle (optional) and last name, date of birth, residential address, mobile phone, emergency contact (name, relationship, phone).
  2. Right to work: status (`NzCitizen`, `AuCitizen`, `NzResident`, `WorkVisa`, `StudentVisa`), visa expiry date for the two visa statuses, and one required proof document (PDF, JPEG or PNG: passport, NZ driver licence or visa grant letter).
  3. Tax and bank: IRD number (8 or 9 digits, IRD mod-11 check digit), tax code (IR330 codes), KiwiSaver status (`Enrolled` with a contribution rate, `OptOut`, `SavingsSuspension`, `NotEligible`), NZ bank account number.
  4. Health declarations: communicable illness, skin condition, allergies, fitness for chiller / cold-storage work, manual lifting; each yes / no with details required on the answer that needs follow-up.
  5. Review and submit (today's `Submitted` transition).
- The same validation on the server (authoritative) and in the browser (instant feedback); every new personal field encrypted at rest like today's.
- HR sees all of it on the candidate detail page, grouped like the wizard.

## Out of scope
- New candidate statuses, contract generation, e-signature, H&S induction (slices 13-16); self-service link resend and the read-only completed view (slice 11); SMS; bank account check-digit (per-bank) validation; a minimum-wage check on the pay rate.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-07). Tests reference these IDs (`docs/rules/03-verification.md` §6).

Decisions (human, Human Gate 1a, all recommended defaults): the recruiter enters only the preferred name and the candidate enters the legal names; on activation the employee gets the legal full name and keeps the preferred name (slice 17); each wizard step is saved on the server on Next; KiwiSaver offers 3.5 % (the default employee rate since 1 April 2026) besides 3 / 4 / 6 / 8 / 10 %; work and student visas need an expiry date; health answers never block, bank numbers are checked for format only, and the pay rate is not checked against the minimum wage.

### Recruiter invite
- **AC-10.1** Given an admin, When creating a candidate with preferred name (≤ 100), email, optional mobile phone (NZ or international format, ≤ 50, today's phone limit; amended at Human Gate 1b), job role (≤ 200) and pay rate (NZD per hour, > 0, ≤ 1000, at most 2 decimals), Then `201` with a `Draft` candidate holding those values; the preferred name takes the place of today's full name (shown in lists and emails), the mobile phone is stored encrypted.
- **AC-10.2** Given a blank, over-long or malformed invite field (pay rate 0, negative, 3 decimals, not a number), When creating, Then `400` naming the field and nothing is stored or emailed.
- **AC-10.3** Given candidates created before this slice (no pay rate, no mobile phone, none of the new wizard fields), Then they still list, open, review and convert as today, and their portal link opens the wizard at the first incomplete step.

### Wizard
- **AC-10.4** Given a valid editable link, When the candidate opens it on a 360 px wide screen, Then the wizard shows one step at a time with a step indicator, needs no horizontal scrolling, and opens at the first step that is not yet complete.
- **AC-10.5** Given a valid step, When the candidate presses Next, Then that step's answers are saved on the server and the next step opens; reloading the link shows the saved answers. An invalid step is not saved and each invalid field shows its message.
- **AC-10.6** Given an expired, replaced or locked link, When saving a step, uploading or submitting, Then the same `404` / `403 expired` / `403 locked` responses and state pages as today (AC-02.10 to AC-02.12, AC-02.20) apply and nothing changes.
- **AC-10.7** Given all steps complete, When the candidate submits, Then the candidate becomes `Submitted` (today's transition); Given any step incomplete, Then `400` naming the first missing field and the status is unchanged.

### Identity
- **AC-10.8** Given legal first (≤ 100), optional middle (≤ 100) and last name (≤ 100), date of birth (past, ≤ 120 years, as today), residential address, mobile phone and emergency contact name / relationship / phone, Then they are stored encrypted; blank required fields or over-long values give `400` naming the field.

### Right to work
- **AC-10.9** Given a right-to-work status of `WorkVisa` or `StudentVisa`, Then a visa expiry date (today or later) is required; for the other three statuses no expiry date is accepted. The status and expiry are stored encrypted.
- **AC-10.10** Given a proof document of type `RightToWork` as PDF, JPEG or PNG (checked by name, content type and file signature, ≤ 10 MB), When uploading, Then `201` and the file is stored encrypted, replacing an earlier one; any other format gives `400`. Submitting without one gives `400` naming the document.

### Tax and bank
- **AC-10.11** Given an IRD number with or without spaces or dashes, Then it is accepted only if it has 8 or 9 digits, lies between 10-000-000 and 150-000-000, and passes the IRD mod-11 check digit (primary weights, then secondary weights when the remainder gives 10); it is stored as 9 digits, encrypted. Any other value gives `400` "This is not a valid IRD number."
- **AC-10.12** Given a tax code from the IR330 list (`M`, `ME`, `M SL`, `ME SL`, `SB`, `S`, `SH`, `ST`, `SA`, `SB SL`, `S SL`, `SH SL`, `ST SL`, `SA SL`, `CAE`, `EDW`, `NSW`, `STC`, `WT`), Then it is stored encrypted; any other value gives `400`.
- **AC-10.13** Given KiwiSaver `Enrolled`, Then a contribution rate from {3, 3.5, 4, 6, 8, 10} % is required; for `OptOut`, `SavingsSuspension` and `NotEligible` no rate is accepted. Stored encrypted.
- **AC-10.14** Given a bank account number in the form bank (2) - branch (4) - account (7) - suffix (2 or 3) digits, with dashes, spaces or none, Then it is stored normalised as `BB-BBBB-AAAAAAA-SSS` (suffix padded to 3), encrypted; any other shape gives `400` "Enter the account as 12-3456-7890123-00."

### Health declarations
- **AC-10.15** Given the five declarations, Then each needs a yes / no answer, and details (≤ 500) are required when the answer needs follow-up (illness, skin condition or allergy = yes; chiller fitness or manual lifting = no). The answers are stored encrypted. No answer blocks submission; HR sees the ones needing follow-up flagged.

### Admin view and security
- **AC-10.16** Given an admin on the candidate detail page, Then every submitted field is shown grouped as in the wizard, with the follow-up health answers and an expired visa highlighted; IRD and bank account are shown in full (payroll needs them).
- **AC-10.17** Given no token or a non-Admin token, When calling any admin candidate endpoint, Then `401` / `403` as today; the public endpoints never return another candidate's data.
- **AC-10.18** Given a double click or two simultaneous step saves, uploads or submits, Then exactly one takes effect per request order and none corrupts another (row lock, as AC-02.19).
