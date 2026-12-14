# Slice 27: Assignment and offboarding dates

## Goal
Assignment end dates and offboarding dates follow real working practice: an assignment can end on a planned future date, and an offboarding date cannot lie before the employee's start date (PRD §12; split from slice 26 at Gate 1b, human, 2026-12-14).

## Scope
- Ending a site assignment accepts a future end date (the last day on site); the assignment stays active through it and ends by itself, derived on read like contract expiry.
- Offboarding completion and site deactivation close scheduled assignments at the earlier of their own end and the offboarding date (or today).
- Starting offboarding refuses a date before a start date that has already been reached.
- UI: the end-assignment dialog accepts a future date; an active assignment with an end date shows "Ends <date>".

## Out of scope
A background job for scheduled ends; reopening an ended assignment; scheduled starts beyond what exists today; changing the employee lifecycle states.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-14, Gate 1a in slice 26; IDs kept from slice 26). Supersedes AC-03.32 ("end date cannot be in the future"); its tests are rewritten to these rules, not deleted. Decision at Gate 1b (human, 2026-12-14): an end date of today keeps the assignment active through today.

### Assignment end dates
- **AC-26.10** Given an active assignment, when the admin ends it with an end date after today (`Pacific/Auckland`), then `200`; the end date is the last day on site, so the assignment stays active through it, shows "Ends <date>", and counts as active on the employee page, the site page and the dashboard until then.
- **AC-26.11** From the day after its end date, the assignment counts as ended everywhere, without any action; the next write that touches it saves the ended state.
- **AC-26.12** Given an assignment with a scheduled end that has not passed, when the admin ends it again with another date (not before the assignment's start date), then the new end date replaces it and an audit row records it.
- **AC-26.13** An end date before the assignment's start date is still `400` under `errors.endDate`.
- **AC-26.14** Given an assignment whose scheduled end is after the offboarding date, when offboarding completes, then its end date becomes the offboarding date (or its start date if later), as AC-06.8.
- **AC-26.15** Given an assignment with a scheduled end that has not passed, when the admin assigns the employee to the same site, then `409` `already_assigned` (unchanged); the admin can bring the end date forward instead.

### Offboarding date
- **AC-26.16** Given an employee whose start date is today or earlier, when the admin starts offboarding with a date before that start date, then `400` under `errors.offboardingDate` and nothing changes.
- **AC-26.17** Given an employee whose start date is after today (a hire who withdraws before starting) or who has no start date, when the admin starts offboarding, then any date is accepted (as AC-06.7).

### Errors and access
- **AC-27.1** Not signed in `401`; an unknown employee or assignment `404`; every refused request changes nothing and writes no audit row.
- **AC-27.2** Browser: the admin ends an assignment next week and it still shows on the site page as active with "Ends <date>".
