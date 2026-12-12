# Slice 23: Operational dashboard

## Goal
The dashboard shows an HR admin what needs their attention today, most urgent first, instead of raw panels and an audit table (approved prototype `docs/design/prototype/Dashboard.dc.html`; PRD §11).

## Scope
- Workforce row: Active, Onboarding, Offboarding and Not assigned to a site, each linking to the filtered employees list.
- Two task lists, overdue (danger) items before pending (warning) ones, each item with a count, the names involved and a link to where it is handled:
  - Onboarding: onboarding links expired, candidates to review, candidates ready to activate.
  - Contracts & compliance: work visas expired, emails failed to send, contracts awaiting signature, H&S acknowledgements outstanding.
- Site allocation (people per site, plus the unassigned workers by name) and recent activity (latest five events in plain sentences, "View all").
- Navigation count badges for candidates to review and failed emails.
- The dashboard API gains the counts and names the page needs (a contract change, allowed by PRD §11 for this slice).

## Out of scope
Trend charts and month-on-month comparisons; turnover rate; a full activity-log page behind "View all" unless Gate 1a adds it; configurable widgets.

## Acceptance Criteria

Status: **DRAFT**. Drafted at this slice's Phase 1 (Gate 1a), including where "View all" leads.
