# Slice 48: First-run set-up and work flow

## Goal
A new company knows what to set up before its first candidate, and daily work needs fewer round trips and loses no input (PRD §16).

## Scope
- A set-up checklist on the dashboard, worked out from existing data: contract template, mandatory H&S document, site, first candidate. It goes away once complete.
- A warning when a candidate is invited while no active mandatory H&S document exists. It does not block the invitation (human, 2026-12-28).
- After activation: a success message, "Assign to a site" and "Next candidate to activate".
- "Discard changes?" when a form or the email template editor with unsaved input is closed.

## Out of scope
A new table for set-up progress; a product tour; sample data; activating several people at once.

## Acceptance Criteria

Status: **CONFIRMED** (2026-12-28, Gate 1a: seven decisions by the human, the others by the gate policy; see "Gate decisions"). "Area" means the permissions of slice 31.

### Set-up checklist
- **AC-48.1** Given a member who may manage at least one of the four areas below, when a step of theirs is open, then the dashboard shows the card "Set up your company" above the workforce tiles, with "n of m done" and the steps in this order. A member sees only the steps whose area they may manage; a member who may manage none sees no card.
  1. Add a contract template: done with at least one active contract template (`contract_templates.manage`).
  2. Add a mandatory H&S document: done with at least one active mandatory H&S document (`hs.manage`).
  3. Add a site: done with at least one active site (`sites.manage`).
  4. Invite your first candidate: done once the company has any candidate, also a closed one (`candidates.manage`).
- **AC-48.2** An open step says in one sentence why it is needed and links to the page where it is done. A done step is marked done in text, not only by colour, and has no link.
- **AC-48.3** Given no active contract template, then step 4 has no link and says that a contract template is needed first, because an invitation is refused without one (AC-13.1). A member without `contract_templates.manage` reads that an owner or admin can add it. Steps 2 and 3 never hold back step 4.
- **AC-48.4** The steps are worked out from the data each time the dashboard loads; nothing is stored and the card cannot be hidden by hand. Once every step the member sees is done, the card is gone. If the last active template, mandatory document or site is deactivated later, the card comes back with that step open.
- **AC-48.5** Given the checklist cannot be loaded, then the rest of the dashboard still works and the card's place offers Retry.

### Inviting without a mandatory H&S document
- **AC-48.6** Given no active mandatory H&S document, when the "New candidate" form is open, then a warning says that this candidate will get no H&S documents to read during onboarding, that a mandatory document added before their activation is sent to them when they are activated, and that one added later must be assigned to them by hand (AC-16.9, AC-17.5). The invitation is not blocked. A member with `hs.manage` gets a link to the H&S documents; everyone else who may invite sees the warning without it.
- **AC-48.7** An active document that is not mandatory, or a mandatory one that is inactive, does not remove the warning. It is worked out again each time the form opens. Given there is no active contract template either, then that existing error comes first and the warning below it.
- **AC-48.8** While that check runs, or when it fails, the invitation can be sent. After a failure the form says it could not check the H&S documents and offers Retry.

### After activation
- **AC-48.9** Given HR activates a worker, then the employee page opens (AC-17.16) with a success message naming the person as an active employee, also when a colleague activated them a moment earlier (AC-17.7). It offers "Assign to a site" and "Next candidate to activate" with the number who can be activated now. A member without `employees.read` stays on the candidate page, which shows "Activated" (AC-17.15) and offers the next candidate there.
- **AC-48.10** "Assign to a site" opens the existing dialog for this employee. The message offers it only while the employee has no current or future assignment. After assigning, the message stays and offers the next candidate. Both this action and the button on the Site assignments card need `employees.manage` and `sites.read`, because the dialog lists the sites.
- **AC-48.11** "Next candidate to activate" opens the candidate page of the one who has waited longest, in the order of the dashboard task "Ready to activate", leaving out people whose visa has expired: they cannot be activated (AC-17.9) and would otherwise be next every time. Nothing is activated without its own confirmation. With nobody left to activate, the message says so. Given people are left out for that reason, then it names their number and links to the candidates who are ready to activate. A person whose email now belongs to an employed employee (AC-17.10, rare) is not left out: their page says why activation is refused, and HR has to resolve it. The next candidate and both numbers need `candidates.manage` and `sensitive_data.read`, as activating does; without them the API answers `403`.
- **AC-48.12** The message belongs to the page view that follows an activation: reload, and Back or Forward to that view, show it again until it is dismissed. Opening the employee any other way does not show it.
- **AC-48.13** Given the next candidate was activated or closed by someone else meanwhile, then their page opens in its current state and offers no activation (AC-17.8). The numbers are read again each time the message is shown. Given they cannot be loaded, then the message and "Assign to a site" still show.

### Discard changes?
- **AC-48.14** Given a sheet or dialog with fields in the company workspace or the platform console holds changed input, when it is closed with the X, Cancel, Escape or a click outside, then "Discard changes?" asks, with "Keep editing" (focused) and "Discard changes". Keep editing, or Escape, returns to the form with every value, chosen file and error as it was. Discard closes it and saves nothing.
- **AC-48.15** Changed means different from what the form showed when it was ready: typed text, dates, choices, ticks, a chosen file, quiz questions. Input that was changed back does not ask. An unchanged form closes at once, as today.
- **AC-48.16** No question after a successful save, on a result such as a new link, for a confirmation without fields, or for a dialog whose only control is one tick box or one selection. While saving, the form cannot be closed, as today.
- **AC-48.17** Given the email template editor holds unsaved changes, when the member leaves the page inside the app (a link, the menu, Back or Forward, switching company, signing out), then the same question asks. Keep editing stays on the page with the text and the address unchanged; Discard continues to where they were going, without a second question from the browser. "Reload" after a conflict, which replaces the text with the saved version, asks too. Preview and the test email do not count as saving. A reader without `emails.manage` is never asked.
- **AC-48.18** The same question asks when the member leaves the page inside the app while a form of AC-48.14 holds changed input, or while a form on the page itself does: the document upload with a chosen file, and the owner invitation in the console.
- **AC-48.19** Given such unsaved input, when the tab is reloaded or closed, then the browser shows its own question (its wording cannot be changed).
- **AC-48.20** Neither the app nor the browser asks when the app itself ends the page or the form, whatever the cause. Examples: the session has expired, a membership, permission or the platform right was lost (AC-33.23, AC-37.10), the company was blocked, a conflict replaces the form with the current state, or the record changed so that the action no longer exists.

### Access and browser
- **AC-48.21** New or changed endpoints answer `401` without a session, never use another company's data, and tell a member nothing about an area they may not read beyond two facts: whether an active contract template exists (AC-48.3) and whether an active mandatory H&S document exists (AC-48.6), both only with `candidates.manage`.
- **AC-48.22** Browser: HR of a new company follows the checklist from the first step to the first invitation, sees the H&S warning before the document exists and not after, and the card is gone at the end. HR activates a worker, assigns a site from the message and opens the next candidate. HR is asked before losing a half-filled form and an edited email template.

### Declaration without H&S documents
- **AC-48.23** Given a candidate with no locked H&S versions, when they sign step 3, then the declaration on the page and in the PDF reads "No Health and Safety documents were assigned to me. I will follow the site's food safety and hygiene rules." It no longer says that they read documents. With at least one document the text of AC-16.6 is unchanged. PDFs signed before are not changed.

### Changes to earlier criteria
- **AC-01.21**: Cancel discards only after the question of AC-48.14 when the input was changed.
- **AC-17.16**: a member without `employees.read` stays on the candidate page after activating (AC-48.9); no built-in role is affected.
- **AC-31.15**: the "Assign to a site" button on the employee page also needs `sites.read` (AC-48.10).
- **AC-16.6, AC-16.9**: the declaration without documents gets its own text (AC-48.23).

## Gate decisions

Gate 1a, drafted 2026-12-28. Reviewed twice by `gate-reviewer`: it agreed with 3, 4, 7, 8, 9, 11, 12 and 14 (8 and 11 after changes). The human accepted the recommendation for 1, 2, 5, 6, 10, 13 (with the exact text of AC-48.23) and 15.

| No. | Decision | Options | Established practice | Choice | Kind | Who |
|---|---|---|---|---|---|---|
| 1 | When the checklist returns | (a) whenever a step is open again; (b) never after the first candidate; (c) a stored "hide" | Set-up guides usually store a dismissal, but a new table is out of scope | (a). A company that never adds a mandatory H&S document or a site keeps the card | root-cause fix | human, 2026-12-28 |
| 2 | Who sees which step | (a) only steps the member may manage; (b) all steps to everyone, read-only | Show only actions the user may take (AC-31.15) | (a) | root-cause fix | human, 2026-12-28 |
| 3 | What completes step 4 | (a) any candidate ever, also closed; (b) an open candidate | Onboarding steps complete on the first occurrence | (a) | root-cause fix | policy, 2026-12-28 |
| 4 | Step 4 without a contract template | (a) no link, with the reason; (b) a link to a form that refuses | Show a blocked step with its reason | (a) | root-cause fix | policy, 2026-12-28 |
| 5 | Who sees the H&S warning | (a) everyone who may invite, link only with `hs.manage`; (b) only with `hs.read` | A warning belongs to the person taking the action | (a); with `candidates.manage` alone it reveals whether a mandatory document is active, and step 4 whether a contract template is (AC-48.3) | root-cause fix | human, 2026-12-28 |
| 6 | Text of the warning | states what happens today (AC-16.9, AC-17.5) and gives no legal advice | Consequence, then the way out | as in AC-48.6, corrected after the review | root-cause fix | human, 2026-12-28 |
| 7 | Where the message after activation shows | (a) on the employee page; (b) a toast; (c) a result inside the dialog | Actions that must stay reachable do not go in a toast that disappears (WCAG 2.2.1) | (a) | root-cause fix | policy, 2026-12-28 |
| 8 | Which candidate is next | (a) longest waiting, as on the dashboard; (b) earliest start date; (c) as (a) without people whose visa has expired | First in, first out queue; blocked items do not hold up the queue | (c), changed after the review | root-cause fix | policy, 2026-12-28 |
| 9 | Which forms ask | (a) every sheet and dialog with fields in the workspace and the console; (b) long forms only | Ask only when changed input would be lost | (a), except a single tick box or selection | root-cause fix | policy, 2026-12-28 |
| 10 | Cancel asks too (changes AC-01.21) | (a) yes; (b) Cancel discards at once | None named: products differ | (a), Cancel sits beside the main button | root-cause fix | human, 2026-12-28 |
| 11 | Leaving the page | (a) ask inside the app and use the browser's question for reload and close; (b) inside the app only | `beforeunload` only while there are unsaved changes | (a), and never two questions (AC-48.17, AC-48.20; added after the review) | root-cause fix | policy, 2026-12-28 |
| 12 | Portals and account pages | (a) not included; (b) included | The portal saves each finished step | (a). Input of the unfinished portal step can still be lost, as today | scope limit | policy, 2026-12-28 |
| 13 | The declaration without documents says "I have read … the documents above" (found in the review; since slice 16) | (a) correct the text in this slice; (b) a slice of its own; (c) leave it | A signed statement is true | (a), two texts and no migration. PDFs signed before keep the old sentence | root-cause fix | human, 2026-12-28 |
| 14 | Forms on the page itself and "Reload" in the email editor | (a) ask as well; (b) sheets and dialogs only | Ask when changed input would be lost | (a) | root-cause fix | policy, 2026-12-28 |
| 15 | "Assign to a site" needs `sites.read` in both places | (a) both; (b) only in the message | An action the member cannot finish is not offered | (a). Built-in roles lose nothing; the API still needs only `employees.manage` | root-cause fix | human, 2026-12-28 |

Gate 1b, approved by the human 2026-12-28 (design: `.ai/current-plan.md`, "Active design notes"; prototype: `docs/design/prototype/Setup.dc.html`).

| No. | Decision | Options | Established practice | Choice | Kind | Who |
|---|---|---|---|---|---|---|
| 16 | Where the set-up status comes from | (a) its own endpoint; (b) more fields in the dashboard overview; (c) four existing lists read by the browser | Load independent parts of a page separately, so one failure stays local | (a): AC-48.5 needs a separate failure, and the invitation form uses the same answer without reading H&S documents it may not see | root-cause fix | policy, 2026-12-28 |
| 17 | Next candidate | (a) an endpoint with the permissions of activating; (b) worked out in the browser from the candidate list | Authorisation and withheld data are decided on the server | (a): the list does not say whose visa has expired, and must not | root-cause fix | policy, 2026-12-28 |
| 18 | How the message survives a reload | (a) the browser's history entry; (b) the URL; (c) browser storage | State of one page visit belongs to its history entry (as the list search since AC-47.16) | (a): a URL could be shared and would show the message to someone else | root-cause fix | policy, 2026-12-28 |
| 19 | The unsaved-input guard | (a) one guard at the root, switched off as a whole when leaving; (b) a blocker in every form; (c) one guard at the root, with Discard per form and a bypass for one navigation | One central leave confirmation (Shopify `leaveConfirmation`) | (c), changed after the review: (a) would have lost a second changed form on the same page | root-cause fix | policy, 2026-12-28 |
| 20 | Buttons of the question | (a) "Keep editing" as the main, focused button, "Discard changes" in the danger style; (b) Discard as the main button | The safe answer has the focus (WAI-ARIA alert dialog practice) | (a) | root-cause fix | policy, 2026-12-28 |
| 21 | Delivery | (a) one slice, the frontend in two runs one after the other; (b) two slices: "Discard changes?" (26 forms and 3 page forms) and the rest | A slice is split only when it is too large to review in one sitting | (a): many files, but most edits are a few equal lines | n/a | human, 2026-12-28 |
| 22 | The screens | the prototype | n/a | as shown | n/a | human, 2026-12-28 |

### Comparison with established products (Gate 1b)
Looked up on 2026-12-28 (search summaries, not the full pages):
- Set-up list: [Shopify](https://shopify.dev/docs/api/app-home/patterns/compositions/setup-guide) shows a checklist with progress and a dismiss button. We follow it, without dismissing (decision 1).
- Unsaved input: [Cloudscape](https://cloudscape.design/patterns/general/unsaved-changes/) and [Shopify](https://shopify.dev/docs/api/app-home/latest/apis/user-interface-and-interactions/save-bar-api) ask before input is lost. We follow them.
- Cancel: [Carbon](https://carbondesignsystem.com/components/modal/usage) closes at once. We ask when something was changed (decision 10).
- Message after an action: [Carbon](https://carbondesignsystem.com/components/notification/usage/) keeps inline messages until they are dismissed. We follow it.

From general knowledge: the focus on the safe button of a question (WAI-ARIA alert dialog practice).
