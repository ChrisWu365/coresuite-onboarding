# Slice 26: Rehire and one email per person

## Goal
A person who has left can be onboarded again, and a person holds exactly one email address in the system (PRD §12). The date rules of PRD §12 are slice 27 (split at Gate 1b, human, 2026-12-14).

## Scope
- An `Inactive` employee no longer blocks their email: a new candidate with it can be created and activated, and the new employee is linked to the earlier one. A person still employed keeps blocking it.
- A candidate that has become an employee no longer counts in any duplicate-email check; its stored email is never changed.
- UI: the candidate and employee pages show the link to the earlier employment.

## Out of scope
Reactivating an `Inactive` employee record (it stays final, AC-06.11); several employment periods inside one employee record; copying a former employee's details into the new candidate; matching returning people by anything other than email; assignment and offboarding dates (slice 27).

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-14, Gate 1a; recommended defaults accepted: a returning person is recognised by email only; an end date is the last day on site; a hire who has not started yet may be offboarded with an earlier date; the rehire candidate starts empty; a scheduled end keeps blocking a new assignment at the same site). Supersedes AC-02.36, AC-03.33 and AC-17.10 where they conflict; their tests are rewritten to these rules, not deleted.

"Employed" means an employee in `OnboardingInProgress`, `Active` or `OffboardingInProgress`. Emails compare case-insensitive and trimmed, through the existing fingerprint lookups (never a decrypting scan).

### Rehire
- **AC-26.1** Given an `Inactive` employee with email E and no employed employee with E, when the admin creates a candidate with E, then `201`; the candidate detail shows "Previously employed" with the former employee's name, end date and a link to their record.
- **AC-26.2** Given an employed employee with email E, when the admin creates a candidate with E, then `409` under `errors.email` saying the person is still employed, and nothing is created (unchanged from AC-02.36).
- **AC-26.3** Given a rehire candidate that is ready, when the admin activates it, then a new employee record is created (its own id, contracts, H&S and site history) with a link to the most recent `Inactive` employee with E; the former record is not changed.
- **AC-26.4** Given an employed employee with E (created after the candidate), when the admin activates a candidate with E, then `409` `employee_email_taken` and nothing changes.
- **AC-26.5** The database allows at most one employed employee per email (unique index on the email fingerprint limited to employed rows), as the backstop behind the email lock; two simultaneous creates or activations with one email give one success and one `409`.
- **AC-26.20** (added at the slice 26 audit, 2026-12-14; behaviour the design adds) Given a former record that a concurrent activation has just linked as its previous employment (reachable only when that former record's email was edited meanwhile), when a second activation tries to link the same record, then `409` under `errors.status` "This former employee has already been rehired." and nothing is created.
- **AC-26.6** The employee detail of a rehired employee shows "Rehire of" with a link to the earlier record; the earlier record shows "Rehired as" with a link to the newer one.

### One email per person
- **AC-26.7** A candidate that has been activated (it has an employee) no longer counts in the duplicate-email checks of candidate creation, activation and employee email change; its stored email is never changed.
- **AC-26.8** Given an employee whose email was changed from A to B, when the admin creates a candidate with A (no other holder), then `201`.
- **AC-26.9** Given an employee's email change to an address held by another employed employee, or by a candidate that is not `Rejected` and not yet activated, then `409` under `errors.email` (AC-03.33 otherwise unchanged); an address held only by `Inactive` employees is allowed.

AC-26.10 to AC-26.17 (assignment end dates, offboarding date) moved to slice 27 with their IDs (Gate 1b split).

### Errors and access
- **AC-26.18** Not signed in `401`; an unknown employee or candidate `404`; every refused request changes nothing and writes no audit row.
- **AC-26.19** Browser: the admin offboards an employee, creates and activates a candidate with the same email, and both employee records link to each other.
