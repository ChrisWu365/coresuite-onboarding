# Slice 62: Activating several candidates

## Goal
HR activates several candidates who are ready in one step (PRD §17). Split from slice 53 on 2026-12-29.

## Scope
- Select rows, or all rows of a tab, in the candidate list, as in the employee list (slice 53).
- Activate the selected candidates. Every rule of the single activation holds for each person; the result names who was activated and who was not, and why.

## Out of scope
Activating with an override reason for many people at once; bulk closing.

## Known facts from slice 53
- The selection, the check before the action, the result list and the limit of 500 exist for employees and can be shared.
- The activation creates an employee, assigns H&S documents and can queue emails, so its locks and speed need their own measurement.

## Acceptance Criteria

Status: **DRAFT** (not written yet; they are drafted when the slice starts).
