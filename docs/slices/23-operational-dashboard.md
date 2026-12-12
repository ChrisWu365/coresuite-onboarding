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

Status: **CONFIRMED** (human, Gate 1a, 2026-12-13). "Today" is the New Zealand day (`WorkCalendar`).

**Workforce row**
- AC-23.1 Given employees exist, when the admin opens the dashboard, then four tiles show: **Active** (employees `Active`, sub-line "Across N sites" = active sites with at least one current assignment of an `Active` employee), **Onboarding** (candidates from `Invited` up to `ReadyForActivation`, sub-line the nearest start dates, e.g. "Start 15–16 Dec", or "None" at 0; employees in the legacy `OnboardingInProgress` status are not counted), **Offboarding** (employees `OffboardingInProgress`; sub-line names the one with the nearest last day and that day, or "None" at 0) and **Not assigned to a site** (`Active` employees with no current assignment; sub-line "Needs a site", or "Everyone has a site" at 0).
- AC-23.2 Each tile links to the list where those people are: Active -> `/employees?status=Active`, Onboarding -> `/candidates`, Offboarding -> `/employees?status=OffboardingInProgress`, Not assigned -> `/employees?site=none` (the employees list gains the site filter in its URL; an unknown value falls back to all sites).

**Task lists**
- AC-23.3 Given the data below, the **Onboarding** list shows, each as one item with a count, the names involved and a link:
  - *Onboarding link expired* (overdue): candidates whose link has expired and whose status still needs it (the machine allows a link regenerate); sub-line "expired N days ago" for the oldest; link -> the candidate when one, else `/candidates`.
  - *Candidates to review* (pending): `PendingReview`, sub-line "oldest N days" from the submission; link -> `/candidates?status=PendingReview`.
  - *Ready to activate* (pending): `ReadyForActivation`; link -> `/candidates?status=ReadyForActivation`.
- AC-23.4 The **Contracts & compliance** list shows:
  - *Work visa expired* (overdue): `Active` or `OffboardingInProgress` employees whose visa expiry date is before today (expired only; no warning ahead of expiry); sub-line the date for one person; link -> the employee when one, else `/employees`.
  - *Email failed to send* (overdue): email jobs in `Failed`; sub-line the email kind and recipient name for one job; link -> `/email-outbox?status=Failed`.
  - *Contracts awaiting signature* (pending): employment contracts in `Sent` whose sign-by date has not passed (employment contracts only; onboarding agreements waiting for a candidate in `ContractReady` are not counted); sub-line "sent N days ago" for the oldest; link -> `/contracts`.
  - *H&S acknowledgements outstanding* (pending): `Pending` acknowledgements of `Active` employees for the current version of each document (a pending row of a replaced version can no longer be acknowledged and is not counted; added at Phase 3, confirmed by the human at Gate 2); count = employees with at least one; sub-line the document and version when all belong to one version; link -> `/hs-documents`.
- AC-23.5 In each list, overdue items (danger tone, "Overdue" tag) come before pending items (warning tone), then in the order above. Items with a count of 0 are not shown. The list header shows "N open", the sum of its items' counts.
- AC-23.6 Names: up to three names, oldest first, then "and N more".
- AC-23.7 Given nothing is open in a list, it shows an empty state ("Nothing to do here") instead of items.

**Site allocation and activity**
- AC-23.8 Site allocation lists active sites with their count of current assignments of `Active` employees, highest first, then by name (sites with 0 included), plus a "Not assigned" row with the names (AC-23.6 rule) when any; the header links to `/sites`.
- AC-23.9 Recent activity shows the latest five audit events, newest first, as plain sentences with the person's name (e.g. "Priya Sharma submitted onboarding details"; no gendered pronouns, unlike the prototype) and a relative time ("2h", "1d"); an event without a known sentence shows "<Name>: <action>"; reason text is never shown. There is no "View all" link (no activity page in this slice).

**Navigation, errors and access**
- AC-23.14 Wizard step saves (`StepSaved` audit rows) never appear in recent activity; the five events shown are the latest other events (human, Gate 1b).
- AC-23.10 The sidebar shows a count badge on **Candidates** (candidates in `PendingReview`) and **Email outbox** (failed email jobs); no badge at 0. The counts refresh when the admin opens any page after an action that changes them (review, retry, cancel).
- AC-23.11 Given the dashboard data request fails, the page shows the shared load error with Retry; the sidebar badges are hidden, never shown as 0 or an error.
- AC-23.12 The new or changed dashboard endpoints return 401 without a session and 403 for a signed-in user who is not an HR admin.
- AC-23.13 With no employees, candidates or sites, the dashboard shows 0 tiles, the two empty task lists, the sites empty state and "No activity yet".
