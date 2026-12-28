# Slice 46: Candidate and offboarding corrections

## Goal
HR can close or correct a candidate at any point, candidates learn what HR asks of them, and a mistaken offboarding can be put right (PRD §16).

## Scope
- Close a candidate before the agreement is signed, with a reason. The email address is free again afterwards.
- Close a candidate after signing with one of three recorded outcomes: the candidate withdrew (date and how they told HR), a condition of the offer was not met (which one), entered in error or duplicate.
- Correct a candidate's details while they are `Invited`.
- "Request changes" emails the candidate the reason and a working link, and HR sees whether it was sent.
- "Send the link by email" is on by default, and a failed email is shown differently from one that was not asked for.
- Cancel an offboarding, change its last day, and see on the dashboard when a last day has passed.

## Out of scope
Ending a signed agreement or an employment; an outcome for "the company changed its mind" after signing; legal advice in the app; deleting candidates; bulk actions.

## Domain invariants
- Closing a candidate records what happened. The app never says that it ends an agreement.
- Signed documents and history are kept.
- Statuses change only through the state machines.

## Acceptance Criteria

Status: **DRAFT** (not written yet; they are drafted when the slice starts).

## Before the design
The human asks a New Zealand employment lawyer to check the three outcomes after signing, and whether the agreement template states its conditions clearly (right to work, H&S induction).
