# Slice 57: Sign-up and trial

## Goal
A company starts a trial without help from the operator (PRD §17). Starts once a few customers have been set up by hand.

## Scope
- Sign-up with a confirmed email address creates the company, its owner and a trial with an end date.
- Protection against abuse and automated sign-ups.
- What happens at the end of a trial, using the tenant status of slice 37.
- A watchdog that the outside check reads, so that a stopped Grafana, Resend key or Resend itself is reported (GAP-50.2, moved from slice 50, 2026-12-29).

## Out of scope
Payment (slice 58); a marketing website; sample data.

## Acceptance Criteria

Status: **DRAFT** (not written yet; they are drafted when the slice starts).
