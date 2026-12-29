# Slice 53: Bulk actions for employees

## Goal
HR handles many people in one step instead of opening each one (PRD §17), first of all after a spreadsheet import of up to 500 people.

## Scope
- Select rows, a page, or everyone a filter lists (up to 500 people) in the employee list.
- Three actions: assign a site, assign one or more H&S documents, email H&S links.
- A check before each action (who, who not and why, how many emails), and the same list as the result.
- Emails in the background stay below the daily limit of the email provider's free plan.

## Out of scope
- Activating several candidates, and selection in the candidate list: [slice 62](62-bulk-activation.md) (split on 2026-12-29).
- Bulk closing, offboarding, ending assignments or deletion; background job queues; saved selections.
- The two assign dialogs that exist (one employee or site; one H&S document to chosen people or everyone) stay as they are.

## Domain invariants
- Every person follows the rules and permissions of the single action and gets the same history entry.
- What the check names is what the action does, unless the data changed in between; the result always says what really happened.
- The action never reaches anyone who was not in the selection HR saw.
- Repeating a request never assigns or emails a person twice.

## Acceptance Criteria

Status: **CONFIRMED (gate policy, 2026-12-29)**: decided by the agent in autonomous mode, not approved by the human.

### Selecting
- **AC-53.1** Given a member who may do at least one of the three actions, then each row of the employee list has a checkbox named after the person, and the header has one for the page (partly ticked when some are). Without such a permission there are no checkboxes. All work by keyboard, and on a phone the area to tap is at least 40 by 40 pixels.
- **AC-53.2** Given someone is selected, then a bar above the list says how many people are selected and how many of them are not on the page shown, offers the actions the member may do, and "Clear". The number is announced to screen readers. The bar stays visible while the list scrolls. After "Clear" the focus is on the header checkbox, or on the list while it is loading.
- **AC-53.3** The selection stays when the page, order, search, tab, site or task changes, so HR can collect people from several searches, and when HR opens an employee and comes back. It ends with "Clear", a reload or a change of company. Nobody can be ticked while the rows shown are not yet those of the typed search, the page or the filter.
- **AC-53.4** A click on the checkbox or its cell only ticks. A click anywhere else on the row opens the employee as before (AC-47.17).
- **AC-53.5** Given the whole page is ticked and the list has more people, then the bar offers "Select all N in this list". The server returns the ids of everyone who matches the same tab, site, task and search at that moment, in the order of the list; they are added to the selection, and the bar shows the number selected. With more than 500 matches it offers "Select up to 500 of N". A failure is shown in the bar and can be tried again.
- **AC-53.6** At most 500 people can be selected: ticking a page or a list adds people until 500 are reached, and the bar then says that this is the most at once. The API answers `400` under `employeeIds` for none or more than 500.

### Checking and doing
- **AC-53.7** Every action first shows a check that saves nothing: how many people it will apply to, who is left out and why, by name, and how many emails will be sent. The button names the number ("Assign 118 people"). When nobody is left, there is no such button.
- **AC-53.8** Each person is decided separately: people the action cannot apply to are left out, the others are saved together in one step. Afterwards the dialog shows the same list as the result, with who succeeded. An unexpected error saves nobody.
- **AC-53.9** Given something changed between the check and the action (someone left, someone else assigned them), then the action applies the rules again and the result names who was left out. People who joined the filter meanwhile are not included.
- **AC-53.10** The three actions need the permissions of the single ones: `employees.manage` for a site, `hs.manage` for H&S documents and links (it includes `employees.read`, AC-35.16). Without them the button is absent and the API answers `403`; when a permission is taken away meanwhile, the dialog says so and nothing is changed. People of another company are answered like people who do not exist: "Not found", without a name.
- **AC-53.11** Given the same request arrives twice, at the same moment or later, then nobody is assigned twice, and nobody is emailed twice by it within 24 hours (AC-53.18). Two requests with overlapping people, chosen documents or retried emails wait for each other and never fail because of each other.
- **AC-53.12** Given the connection is lost or the server answers with an error during the action, so that nobody can tell whether it was saved, then the dialog says that the result is unknown and offers to check again; people already done are then left out.
- **AC-53.13** After an action the lists, the site, the H&S documents and the dashboard show the new state, and the selection stays, so the next action can use the same people.

### Assign a site
- **AC-53.14** HR chooses an active site, an optional role and a start date for everyone. Left out: people who have left, whose own start date is later, or who already have an open assignment at this site (an assignment whose scheduled end has passed does not count, and is closed). Each one gets the history entry of a single assignment. An unknown site is `404`, a deactivated one `409`; nobody is saved. Nobody is emailed, and the check says so.
- **AC-53.15** Given a site is deactivated or an employee's offboarding is completed at the same moment, then one waits for the other, and no active assignment is left at an inactive site or for someone who has left.

### Assign H&S documents
- **AC-53.16** HR chooses 1 to 20 active H&S documents. Each person gets the current version of those they do not have yet. Left out: people who have all of them, and people who are offboarding or have left. An unknown document is `404`, a deactivated one `409`; nobody is saved.
- **AC-53.17** Each person who gets something new is sent one email with a link, however many documents were chosen, and none when a link email to them is already waiting. The check gives the number of emails before.

### Email H&S links
- **AC-53.18** Each selected person is sent an email with a new link, and the check says that their earlier links stop working. Left out: people who are offboarding or have left, people whose link email is still waiting ("An email is already waiting"), and people who got a new link in the last 24 hours, by email or copied by HR ("Got a link in the last 24 hours"). The check says that a link can be copied on the person's own page when it is needed sooner.

### Sending limits
- **AC-53.19** Given the email provider reports a daily limit (its free plan: 100 a day, reset at midnight UTC), then H&S link emails stop at 80 a day, and the rest go out on the following days without anybody doing anything. The other 20 stay free for sign-in, invitation and candidate emails. Companies that have emails waiting share what is left of the day in turns of at most 10 link emails; a company that queues its emails after the 80 are used waits until the next day. Candidate emails never wait behind link emails. Without a daily limit nothing changes (100 per request, AC-07.7). Right after a restart it is not known yet whether there is a limit: until the provider has answered one ordinary email (an invitation, for example), the 80 a day and the turns of 10 hold as well. The check says that the rest may follow on later days when more than 80 emails are to be sent.
- **AC-53.20** Given the provider refuses an email because the daily or monthly limit is used up, then queued emails wait until after the next midnight UTC and are tried again, once a day while a monthly limit lasts. This does not count as a failed attempt, so they do not end as "Failed", and it raises no "email failed" alert. Emails of the same turn that were already sent stay sent. In the email log a waiting email whose time has come says "Waiting to be sent" instead of a time in the past.

### Speed and import
- **AC-53.21** With 200 existing and 500 imported, selected people, each request of this slice answers within 1 second on a developer machine (selecting everyone within 300 ms), while no batch of emails is being sent, and the number of database statements does not grow with the number of people. No request of this slice waits for an email provider while it holds the lock for queueing link emails, so emails being sent to some people never hold up the others. A site action, a copied link or a single link email can wait for a batch that is being sent to the same people (at most 10 seconds).
- **AC-53.22** The result page of an import says that sites and H&S documents can be given to many people at once in the employee list, and links there.

### Changes to earlier criteria
- AC-05.11 and AC-07.4: a refusal because the provider's daily or monthly limit is used up is no longer a failed attempt (AC-53.20). Every other failure stays one.
- AC-07.7 and AC-29.40: with a daily limit a turn holds at most 10 H&S link emails instead of 100 (AC-53.19).

## Comparison with other products
Looked up on 2026-12-29 (search excerpts):
- **Select all**: [Elastic UI](https://eui.elastic.co/docs/patterns/tables/table-selection/) and [PatternFly](https://www.patternfly.org/patterns/bulk-selection/) tick the page first and then offer everyone on all pages, with the number. We do the same.
- **Keeping the selection**: [Emplifi's design system](https://soul.emplifi.io/latest/patterns/patterns/selection-G3EThl0p) keeps it across filters, searches and pages until it is cleared. We do too, and say how many are not on the page.
- **Bulk actions in an employee directory**: [KinHR](https://intercom.help/kinhr/en/articles/5137635-bulk-actions-in-the-employee-directory) and [Factorial](https://help.factorialhr.com/en_US/assign-employees-to-workplace-areas) select people and change their location in one step. No page we found says how BambooHR or Employment Hero do it.

From general knowledge, not looked up: Gmail selects the page and then "all conversations that match"; Google's API guidelines call a check that saves nothing `validate_only`.

Different from most: we show who is left out *before* the action, not only after it, because our actions email people.

## Gate decisions
Decided by the agent in autonomous mode, not by the human.

| # | Decision | Practice and reason |
|---|---|---|
| 1 | First actions: assign a site, assign H&S documents, email H&S links. Candidates and their activation move to slice 62. | These are what an import leaves to do. Activation has far stricter rules, and the slice would be too large to review. |
| 2 | "All of a filter" becomes a fixed list of ids when HR selects it; the action gets ids, never a filter. | The set cannot grow between looking and acting. Gmail and Google Drive style "select all" on a query can. *Root-cause fix.* |
| 3 | At most 500 people per action, as the import and the H&S assignment; beyond that the first 500 of the list. | One limit everywhere; no dead end for a company with 700 people. |
| 4 | Each person is decided separately; the accepted ones are saved in one transaction. | Partial success with a result per item is the usual practice for bulk endpoints; one transaction means a crash leaves nothing half done. |
| 5 | A check that saves nothing before every action, through the same code (`validateOnly`). | Google API guideline AIP-163. The check cannot disagree with the rules. |
| 6 | The existing H&S assign dialog and its all-or-nothing rule stay (AC-05); the writes are shared. | A confirmed criterion is not changed on the way. |
| 7 | Several H&S documents in one action (at most 20), with one email per person: all rows are written first, then the emails are queued once. | Assigning them one after another would send one email each. |
| 8 | Bulk links leave out people whose link email waits or who got a link in the last 24 hours; no idempotency key table. | *New business rule.* Protects against a double click, a repeated request, a second colleague, and against killing a link HR just copied. After 24 hours a repeat is a wanted reminder. |
| 9 | H&S link emails stop at 80 a day on a plan with a daily limit, companies in turns of 10; a used-up limit is no failed attempt. The numbers are constants, and the count lives in memory (it is read from the provider's answers). | Until now everything over 100 a day ended as "Failed" after about 80 minutes and used up the emails for password resets. *Root-cause fix.* No paid plan needed. After a restart the emails sent earlier that day are not known until the provider's next answer with a number; until then link emails can use up part of the reserve. |
| 10 | The selection survives page, search and filter changes, an action, and opening an employee; it is kept in memory of the browser tab only. | Collecting people from several searches is the daily use; the check lists names before anything happens. |
| 11 | ~~While someone is selected, a row click ticks the row.~~ Dropped after the review. | It contradicted AC-47.17, and a click beside the box no longer loses the selection. |
| 12 | People are locked `FOR NO KEY UPDATE` for a site assignment, where the single action uses `FOR UPDATE`. | `docs/rules/01` §5: the key does not change, and the two exclude each other all the same. |

Review (`gate-reviewer`, 2026-12-29): decisions 2 to 6 and 10 agreed. 1, 8, 9 and 11 were `HUMAN` topics (scope, a new business rule, paid plan, a confirmed criterion) and were decided by the agent under §0. The review also found two ways to a deadlock, one company using up the day for the others, and sent emails that could be sent again; the design was changed for each. The second round agreed with 7, 11 and 12 and found three more lock cases (activation, reading while the sender commits, copying a link), which are in the design too.
