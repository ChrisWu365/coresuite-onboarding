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

## Legal basis (not checked by a lawyer)
The human decided on 2026-12-29 that this slice no longer waits for a lawyer; the check happens before the first real client (`docs/human-notes.md`). Looked up on 2026-12-29:
- A person who was offered work and accepted it is a "person intending to work", and the law counts them as an employee before the first day (Employment Relations Act 2000, sections 5 and 6; read in search excerpts of legislation.govt.nz, not on the page itself). So closing a record can never be shown as ending the agreement.
- An offer made subject to checks can be withdrawn when a condition is not met; the conditions and their result must be clear in writing, and it is good practice to talk to the person first ([employment.govt.nz, Tests and checks](https://www.employment.govt.nz/starting-employment/hiring/tests-and-checks), read).
- The employer keeps the signed agreement and gives a copy on request (section 64; search excerpts only).

## Acceptance Criteria

Status: **CONFIRMED (gate policy, 2026-12-29)**, decided by the agent after a `gate-reviewer` round, not approved by the human. AC-46.7 to AC-46.12 were accepted by the human on 2026-12-28 (slice 46, Gate 1a) and keep their IDs; AC-49.1 to AC-49.12 are the agent's (autonomous mode).

- **AC-46.7** Given a candidate in `ContractSigned` or `ReadyForActivation`, when HR chooses "Close candidate", then they must choose one of three outcomes: "The candidate withdrew", "A condition of the offer was not met", "Entered in error or duplicate". A free reason alone is refused with `400`, and an outcome sent for a candidate who has not signed is refused with `400`.
- **AC-46.8** "The candidate withdrew" needs the date they told HR (not after today in New Zealand, and not before the day they signed) and how: email, text message, phone, in person or letter. A note is optional.
- **AC-46.9** "A condition of the offer was not met" needs the condition: right to work, H&S induction not completed, or another condition written in the agreement. The last one needs a note naming it. "H&S induction not completed" is refused once the induction is signed.
- **AC-46.10** "Entered in error or duplicate" needs a note.
- **AC-46.11** The dialog says that closing records what happened and does not end the signed agreement, and that a candidate for whom none of the outcomes is true must not be closed here. No text in the app says that the agreement ended.
- **AC-46.12** Given a candidate closed after signing, then the agreement stays `Signed`; HR can still download it, its certificate and any H&S acknowledgement; and the candidate page and history show the outcome with its date, way or condition, and note.
- **AC-49.1** The rules of slice 46 for a closed candidate also hold after signing: AC-46.4 (the link answers `closed`), AC-46.5 (the email is free again), AC-46.6 (no task, no action), AC-46.13 (what not to write in a note), AC-46.31 (access) and AC-46.32 (one after the other, here also closing and activating).
- **AC-49.2** The note has at most 500 characters, so that the outcome and the note fit in one history entry. A field that does not belong to the chosen outcome is refused with `400` under its name. A refused request changes nothing and writes no history.
- **AC-49.3** Given the "Close candidate" dialog was opened before the candidate signed, when HR sends the reason after the signing, then nothing is closed, the dialog closes, and the page shows the current state with the message that the candidate has signed and that HR must choose what happened. Given the candidate signs the induction while HR has chosen "H&S induction not completed", then the refusal shows at the condition and that choice is gone; the rest of the input stays. Given the candidate was activated or closed meanwhile, then `409`, the dialog closes, and the page shows the message and the current state. An open dialog never turns into the other one by itself.
- **AC-49.4** The dialog also says that the link stops working, that the candidate is not told by email, and that the signed documents stay here, because the candidate can no longer open them through the link. It asks HR to tell the candidate themselves and to send copies of the signed documents if the candidate asks.
- **AC-49.5** Given a completion email (AC-16.12) that has not been sent or has failed, when the candidate is closed, then it is cancelled: it is not sent, it is not retried and it causes no "email failed" task. This also holds when the sender works on it at the same moment. An email already sent stays as it is. The email list shows the job as cancelled; the candidate's history gets no extra entry.
- **AC-49.6** The sample agreement has a heading "Conditions of the offer" with a placeholder that asks the employer to state each condition, such as the right to work and the H&S induction, and what happens when one is not met. It holds no drafted clause (AC-20.5).
- **AC-49.7** Given a candidate closed before signing, then nothing changes: a reason of 1 to 1000 characters, no outcome (AC-46.1, AC-46.2).
- **AC-49.8** Browser: HR closes a candidate who has signed the agreement as withdrawn, sees the outcome on the page and in the history, and can still download the signed agreement; the link says that the application is closed.
- **AC-49.9** Given an agreement was signed in the app, then its sealed PDF cannot be replaced or removed by an upload, in any status and also after the activation: an upload of the type "Signed contract" for that candidate answers `409` (the employee upload has always refused this type with `400`), and the file, its hash and its certificate stay as they were. (Found in the review; possible since slice 14.)
- **AC-49.10** Given a `ReadyForActivation` candidate from before the agreement flow, who has no signature in the app, then closing also needs an outcome, and the date they told HR has no earliest day. The texts say "a signed agreement", which is true with and without one.
- **AC-49.11** Given a closed candidate, when their link is opened, then the page says "This application is closed" and "You can no longer use this link. Please contact HR if you have a question." It no longer says that there is nothing more to do, because that is not true for someone who has signed.
- **AC-49.12** Given several reasons to refuse, then they are checked in this order: `404`, `409` for the status, `400` for the missing or unexpected outcome, `400` for a field that depends on the stored record. A request that is wrong by itself (blank reason, note too long, a missing field) is refused with `400` first.

### Changes to earlier criteria
- **AC-46.14**: closing is now offered in `ContractSigned` and `ReadyForActivation`, with an outcome. `Active` and `Closed` still answer `409`. A reason without an outcome for a signed candidate is now `400`, not `409` (AC-46.7).
- **AC-16.12**: a failed completion email of a closed candidate is cancelled and can no longer be retried.
- **AC-14.9, AC-16.13**: the candidate's own downloads end with the closing; HR can still download and send the documents.
- **AC-46.4**: the text below the title changes (AC-49.11); the answer stays `403 closed`.

## Gate decisions

Gates 1a and 1b, drafted and reviewed 2026-12-29 (autonomous mode, `docs/rules/06-gate-decisions.md` §0). The `gate-reviewer` agreed with 2, 5, 6 and 7, marked 1, 3, 4, 9 and 10 as topics for the human (law, privacy, screen), and disagreed with 8. The agent decided all of them; the human has approved none. Decisions 11 to 14 come from the review.

| No. | Decision | Options | Established practice | Choice | Kind |
|---|---|---|---|---|---|
| 1 | Go on without the lawyer's check | (a) build with cautious wording; (b) wait | none; the human decided on 2026-12-29 not to wait | (a); the app records facts and never says that an agreement ended | n/a |
| 2 | A stale dialog after signing | (a) `400` under `outcome`, the page reloads with a message; (b) close anyway with the free reason | Judge by the current state under the lock (AC-46.32) | (a) | root-cause fix |
| 3 | The unsent or failed completion email | (a) cancel it with the closing; (b) let it be sent; (c) leave it to fail | Withdraw queued work whose reason is gone | (a): "Your onboarding is complete" would be wrong after a closing, and (c) leaves a dashboard task nobody can solve. HR can send the signed documents by hand | root-cause fix |
| 4 | How to store the outcome | (a) four columns on the candidate, the note in `review_note`, one readable sentence in the history; (b) only a sentence; (c) a table of its own | Store a coded reason as data, not as prose | (a): (b) needs no migration but cannot be counted or changed in wording later; (c) is a table for one row per candidate. The unmet condition is encrypted like the work rights status (AC-10.9) and is left out of the stored history row; the detail adds it when it is read. For "another condition" the note names it, and notes are stored as plain text, as since slice 02; the dialog asks HR not to write health, identity or bank details. Corrected after gate 2: the first version stored it as plain text | root-cause fix |
| 5 | Note length | (a) 500; (b) 1000 and a longer `audit_logs.reason` | Collect only what is needed (Privacy Act 2020, principle 1) | (a) | root-cause fix |
| 6 | API | (a) the same `close` endpoint, `reason` or `outcome` with its fields; (b) a second endpoint | One operation, one endpoint | (a): permission, lock and response are the same | root-cause fix |
| 7 | State machine | (a) a second trigger `CloseSigned`; (b) `Close` from every status and the rule in the handler | Rules of a transition live in the machine (`03-verification.md` §1) | (a): the entity cannot be closed after signing without an outcome | root-cause fix |
| 8 | Locks for decision 3 | (a) lock the waiting jobs first (waiting `FOR UPDATE`), then the candidate, then pick up with `SKIP LOCKED` a job queued in between; (b) candidate first and only `SKIP LOCKED` | Take locks in one order: job, then candidate, as the sender does | (a), changed after the review: with (b) a retry that rolls back would leave a failed job behind. The sender also cancels a job whose candidate is `Closed` | root-cause fix |
| 9 | The dialog | (a) one dialog with three choices and the fields of the chosen one, nothing preselected; (b) three buttons | Progressive disclosure; no default for a consequential choice | (a) | root-cause fix |
| 10 | Sample agreement | (a) add the heading "Conditions of the offer"; (b) leave it | The offer states its conditions (employment.govt.nz) | (a), a placeholder only | root-cause fix |
| 11 | Overwriting the sealed PDF (AC-49.9) | (a) refuse to replace a document that a signature points to; (b) hide the upload for closed candidates | Signed records cannot be changed | (a), for candidates and employees | root-cause fix |
| 12 | Which dialog is open | (a) fixed when it opens; (b) follows the status | An open form does not change under the user | (a) | root-cause fix |
| 13 | Text of the closed link | (a) one text that is true for everybody; (b) another text for people who have signed | Do not reveal details on a public link (AC-46.4) | (a) | root-cause fix |
| 14 | Candidates without a signature (AC-49.10) | (a) an outcome without an earliest day; (b) refuse to close | Old rows must stay usable | (a) | root-cause fix |

### Comparison with established products
From general knowledge, not looked up: applicant tracking systems such as Greenhouse and Workable record a coded reason when an applicant is rejected or withdraws, usually from a list the company can edit, and can email the applicant from the same dialog. We follow the coded reason with a note. We do not follow the editable list (AC-46.7 allows exactly three outcomes) or the email (AC-46.4).
