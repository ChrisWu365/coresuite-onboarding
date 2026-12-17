# Slice 41: Log of who viewed sensitive details

## Goal
The business can answer who viewed a person's sensitive details and when (PRD §14, launch checklist: before the first outside customer). Added by the human, 2026-12-17; delivered after slice 40.

## Scope
- A log entry when a member views personal details, health answers or pay rates, or downloads a personal file: who, whose record, which group, when. Never the values.
- Entries belong to one tenant, like every `hr` table (tenant column, row-level security), and cannot be changed or deleted through the application.
- A way for the people allowed to read the log to see it.

## Out of scope
Alerts on unusual viewing; views by candidates and employees of their own details through their links; views from before this slice.

## Depends on
Slice 40: the server decides there, per group (`Personal`, `Health`, `Pay`) and per file, whether details are sent.

## Acceptance Criteria

Status: **DRAFT** (not written yet; Human Gate 1a of this slice).

## Open questions for Gate 1a
1. What counts as viewing? Today the details are sent when the page opens, and "Show" only unmasks them on screen. Recommended: send a group only when someone presses "Show", and log that. It changes AC-28.8 ("the API returns the same data as before") and adds a request per "Show".
2. Pay rates are shown without masking (AC-28.1), so they have no "Show". Are they logged when the page opens, put behind "Show", or left out of the log? No default yet.
3. Who may read the log? Recommended: `Owner` only, with a new permission.
4. Where is it shown? Recommended: on the candidate's and the employee's page, not as a separate report.
5. How long are entries kept? No default yet: it depends on the privacy review in the launch checklist.
