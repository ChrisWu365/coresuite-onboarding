# Slice 46: Candidate and offboarding corrections

## Goal
HR can close a candidate before the agreement is signed and correct an invited one, candidates learn what HR asks of them, and a mistaken offboarding can be put right (PRD §16).

## Scope
- Close a candidate before the agreement is signed, with a reason. The email address is free again afterwards.
- Correct a candidate's details while they are `Invited`.
- "Request changes" emails the candidate the reason and a working link, and HR sees whether it was sent.
- "Send the link by email" is on by default, and a failed email is shown differently from one that was not asked for.
- Cancel an offboarding, change its last day, and see on the dashboard when a last day has passed.

## Out of scope
Closing a candidate who has signed (slice 49); ending a signed agreement or an employment; legal advice in the app; deleting candidates; bulk actions.

## Domain invariants
- Closing a candidate records what happened. The app never says that it ends an agreement.
- Signed documents and history are kept.
- Statuses change only through the state machines.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-28, Gate 1a: all recommended defaults). AC-46.7 to AC-46.12, closing after signing, moved to slice 49 with their IDs (human, Gate 1a).

### Closing before the agreement is signed
- **AC-46.1** Given a candidate in `Invited`, `PendingReview` or `ContractReady`, when HR chooses "Close candidate" and gives a reason (1-1000 characters), then the candidate is closed, which is final, and the history records who, when and the reason. This action replaces "Reject"; candidates rejected earlier keep their reason and history.
- **AC-46.2** Given a blank or too long reason, then `400` under `errors.reason` and nothing changes.
- **AC-46.3** Given a `ContractReady` candidate, when it is closed, then its unsigned agreement becomes `Cancelled` in the same transaction; the PDF is kept.
- **AC-46.4** Given a closed candidate, when their link is opened, used to save, submit or sign, or used to ask for a new link, then the answer is the neutral "This application is closed" (`403 closed`), without the reason or any details. The candidate gets no email about the closing.
- **AC-46.5** Given a closed candidate, when HR invites a candidate with the same email, then it is accepted (the other rules of AC-26.1 to AC-26.9 still apply). The closed record, its documents and its history stay readable, and its data is not copied.
- **AC-46.6** Given a closed candidate, then it no longer counts as onboarding and appears in no dashboard task about candidates. The list still finds it with the "Closed" filter, and its page offers no action that changes its status, link or details.

### Closing: common rules
- **AC-46.13** The reason is visible to everyone who may open the candidate, so the dialog asks HR not to write health, identity or bank details in it.
- **AC-46.14** Given a candidate who has signed (`ContractSigned`, `ReadyForActivation`), is `Active` or is already closed, then "Close candidate" is not offered and the API answers `409`. Slice 49 adds closing after signing.

### Correcting an invited candidate
- **AC-46.15** Given an `Invited` candidate, also after "Request changes", when HR corrects the preferred name, email, job role, pay rate or start date, then the change is saved under the rules of the invitation. A start date is checked against today only when it changes. The contract template, the review setting and what the candidate entered cannot be changed here.
- **AC-46.16** Given a changed email, then the old link stops working at once, and a new link with a full 7 days is emailed to the new address. The result shows whether it was sent, as in AC-46.24. Without an email change the link stays as it is and nothing is sent.
- **AC-46.17** Given an email held by an employed employee or another open candidate, then `409` under `errors.email` and nothing changes. The candidate's own address, also in another letter case, is not a duplicate.
- **AC-46.18** Given a candidate who has already saved details or uploaded a document, when HR changes the email, then a member without all three permissions for sensitive details is refused with `403`, because the new link opens those details (as AC-31.23). The dialog says that the saved details stay, and that a record filled in by the wrong person should be closed instead.
- **AC-46.35** (added at the audit; confirmed by the human at Gate 2, 2026-12-28) Given an `Invited` candidate, when a member without `pay.read` changes the email, then `403` and nothing changes, and the email field is locked with an explanation: the new link leads to the agreement, which states the pay rate. The other fields can still be corrected.
- **AC-46.19** A member without `pay.read` does not see the pay rate field, and sending one is refused with `403` (as AC-31.20).
- **AC-46.20** Given a correction, then the history names the changed fields and who changed them, without the old or new email or pay rate. Saving without a change writes nothing.
- **AC-46.21** Given a candidate in any other status, then the action is not offered and the API answers `409`.

### Emails to candidates
- **AC-46.22** Given a `PendingReview` candidate, when HR requests changes with a reason, then the candidate is `Invited` again and is emailed the reason and a new link valid for 7 days; the old link stops working. The portal still shows the reason (AC-13.14).
- **AC-46.23** That email is a new template with predefined wording, editable, previewable and resettable like the others (AC-08 rules). The reason appears as plain text, whatever characters it contains. The dialog says that the reason is sent by email.
- **AC-46.24** Given an invitation, a new link, an approval, a correction with a new email or a request for changes, then HR sees one of three results: "sent", "not sent, because you chose not to" (invitation and new link only) or "sending failed". A failure is shown as an error and says what to do: copy the link, or, without access to it, ask a colleague with full access for a new one. A failed email never undoes the saved change.
- **AC-46.25** In the invitation form and the "Regenerate link" dialog, "Send the link by email" is ticked by default and can be unticked.

### Offboarding
- **AC-46.26** Given an employee in `OffboardingInProgress`, when HR cancels the offboarding and confirms, then the employee returns to the status they had before, the offboarding date and notes are cleared, and the history records the cancellation with the date that was planned. This also works after the last day has passed, until the offboarding is completed. Site assignments and contracts do not change.
- **AC-46.27** The confirmation says that H&S documents assigned to others during the offboarding were not assigned to this employee and should be checked.
- **AC-46.28** Given an employee in `OffboardingInProgress`, when HR changes the last day, then the new date is saved under the rules of AC-26.16 and AC-26.17, the notes stay, and the history records the old and the new date. The same date again writes nothing.
- **AC-46.29** Given an employee in any other status, then cancelling or changing the last day answers `409`. An `Inactive` employee stays final (AC-06.11).
- **AC-46.30** Given employees in `OffboardingInProgress` whose last day is before today in New Zealand, then the dashboard shows an overdue task "Last day has passed" with their number and names, longest overdue first. With one person it opens that person; with more it opens the employee list filtered to offboarding. On the last day itself it does not show. It needs `employees.read`.

- **AC-46.34** (added at Gate 1b, 2026-12-28) Given an employee in `OffboardingInProgress` whose last day is before today in New Zealand, then their page shows "The last day has passed" with the date and says to complete the offboarding, change the last day or cancel it. On the last day itself it does not show.

### All actions
- **AC-46.31** Not signed in `401`; without `candidates.manage` or `employees.manage` `403`, and the action is not shown; an unknown record or one of another company `404`. A refused request changes nothing, sends nothing and writes no history.
- **AC-46.32** Given two actions on the same record at the same time (closing and the candidate signing, correcting and the candidate submitting, cancelling and completing an offboarding), then they run one after the other, and the second is judged by the status the first left.
- **AC-46.33** Browser: HR closes an invited candidate and invites the same email again; HR corrects a mistyped email, the old link stops working and the new one opens; HR starts an offboarding, changes the last day and cancels it.

### Changes to earlier criteria
- **AC-13.5, AC-13.14, AC-13.15**: "Reject" becomes "Close candidate" and is allowed in more statuses; "Request changes" sends an email with a new link instead of only extending the old one.
- **AC-31.23**: also covers correcting an email and requesting changes.
