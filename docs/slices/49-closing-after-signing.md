# Slice 49: Closing a candidate after signing

## Goal
HR can close a candidate who has signed the agreement but will not start, and the record says truthfully what happened (PRD §16, decision 5).

Split from slice 46 (human, 2026-12-28, Gate 1a), because it waits for a lawyer's check.

## Scope
- Close a candidate after signing with one of three recorded outcomes: the candidate withdrew (date and how they told HR), a condition of the offer was not met (which one), entered in error or duplicate.

## Out of scope
Ending a signed agreement or an employment; an outcome for "the company changed its mind"; legal advice in the app; deleting candidates.

## Domain invariants
- Closing a candidate records what happened. The app never says that it ends an agreement.
- Signed documents and history are kept.
- Statuses change only through the state machines.

## Before the design
The human asks a New Zealand employment lawyer to check the three outcomes, and whether the agreement template states its conditions clearly (right to work, H&S induction). A change the lawyer asks for goes into the criteria first.

## Acceptance Criteria

Status: **DRAFT**. The human accepted these on 2026-12-28 (slice 46, Gate 1a); they become `CONFIRMED` after the lawyer's check. They keep their slice 46 IDs.

- **AC-46.7** Given a candidate in `ContractSigned` or `ReadyForActivation`, when HR chooses "Close candidate", then they must choose one of three outcomes: "The candidate withdrew", "A condition of the offer was not met", "Entered in error or duplicate". A free reason alone is refused with `400`, and an outcome sent for a candidate who has not signed is refused with `400`.
- **AC-46.8** "The candidate withdrew" needs the date they told HR (not after today in New Zealand, and not before the day they signed) and how: email, text message, phone, in person or letter. A note is optional.
- **AC-46.9** "A condition of the offer was not met" needs the condition: right to work, H&S induction not completed, or another condition written in the agreement. The last one needs a note naming it. "H&S induction not completed" is refused once the induction is signed.
- **AC-46.10** "Entered in error or duplicate" needs a note.
- **AC-46.11** The dialog says that closing records what happened and does not end the signed agreement, and that a candidate for whom none of the outcomes is true must not be closed here. No text in the app says that the agreement ended.
- **AC-46.12** Given a candidate closed after signing, then the agreement stays `Signed`; HR can still download it, its certificate and any H&S acknowledgement; and the candidate page and history show the outcome with its date, way or condition, and note.
- **AC-49.1** The rules of slice 46 for a closed candidate also hold after signing: AC-46.4 (the link answers `closed`), AC-46.5 (the email is free again), AC-46.6 (no task, no action), AC-46.13 (what not to write in a note), AC-46.31 (access) and AC-46.32 (one after the other, here also closing and activating).
