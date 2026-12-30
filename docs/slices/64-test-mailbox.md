# Slice 64: A test mailbox for the browser tests

## Goal
The browser test stack sent no email, so nobody but the seeded Owner could ever sign in there. With a mailbox inside that stack a test accepts an invitation and uses the product as a second person. This closes the browser gaps noted for slices 33, 34, 35, 51, 55, 59 and 60.

## Scope
- A small stand-in for the Resend API that runs only in the browser test stack and keeps what it receives in memory.
- One Playwright helper that waits for an email by its recipient, and one that lets an invited person join and sign in.
- Journeys as a second person, and the existing specs brought in line with a stack that sends email.

## Out of scope
A change of what the product does, a screen, a migration, a new setting for the server; a package; simulating Resend's daily limit or request rate in the browser tests (integration and unit tests cover them); password reset by email in the browser; a new two-factor phone.

## Domain invariants
- The browser test stack never sends a real email, whatever the machine's `.env` or shell holds.
- With a real key, email goes to Resend and nowhere else. No setting can name another address.
- The mailbox is in no file and no image that reaches a server.

## Acceptance Criteria

Status: **CONFIRMED (gate policy, 2026-12-31)**: decided by the agent in autonomous mode, not approved by the human.

### The mailbox
- **AC-64.1** Given the application sends through its real sender, when it posts one email or a batch, then the mailbox answers as Resend does (an id per accepted email; in a batch, the rejected ones by their place) and keeps recipient, sender, reply-to, subject, text and the names and sizes of the attachments.
- **AC-64.2** Given a recipient whose address contains `undeliverable`, then a single email is refused with Resend's validation error and nothing is kept; in a batch only that email is rejected.
- **AC-64.3** Given a test asks for the emails of one address, then it gets only those, oldest first, whatever the letter case. Waiting for one ends after a time limit with a text that names the address, the subject looked for, and the subjects that did arrive.
- **AC-64.4** The mailbox writes no address, text or link to its log, and refuses a request to send that does not carry the test key.

### Safety
- **AC-64.5** Given the machine's `.env` or shell holds a real `RESEND_API_KEY` or `EMAIL_FROM`, then no container of the browser test stack gets either: the api has the fixed test key and Grafana's email is off. This holds however the stack is started with the override file.
- **AC-64.6** Given any key but the fixed test key, then the application sends to `https://api.resend.com`. There is no setting for the address. Only the test key selects the mailbox, whose address is fixed in the code and exists only inside the test stack.
- **AC-64.7** The start-up entry says `test mailbox` instead of `on` when the test key is used, and never holds a key.
- **AC-64.8** The mailbox is only in `docker-compose.e2e.yml`. Its port is published on `127.0.0.1` with a number that Docker chooses, and the run reads that number. No deploy file names it.
- **AC-64.9** Apart from the rate limits, the browser test stack differs from production in exactly these settings: the api's email key and sender, Grafana's email switched off, and the mailbox itself. A test lists them and fails for any other.

### Existing specs
- **AC-64.10** Every spec that relied on "no email is sent" states what is true now. The path "the email failed, here is the link" stays tested in the browser for candidates, contracts, members and platform owners, with a recipient the mailbox refuses.
- **AC-64.11** Given an email was sent, then the browser tests open the link from the email itself, for a candidate's new link, a corrected address, an employee's H&S link, and an invitation.

### Journeys as a second person
- **AC-64.12** (AC-33.6 to 33.8) An invited person opens the link from the email, chooses a password, sets up two-factor sign-in, reads "You joined", and works in the company. They sign out and in again. The Members page shows them. The used link says so.
- **AC-64.13** (AC-55.26, AC-59) A member limited to one site sees only the person of that site: in the employee list, on the dashboard and in the search. The address of another person's page answers "not found".
- **AC-64.14** (AC-35.15) A member with a custom role sees the menu entries of that role only, and a page outside it says that they have no access. When the Owner takes a right away, the open page follows without a new sign-in.
- **AC-64.15** (AC-34.8, AC-60.5, AC-60.6, AC-60.9) The administrator invites the first Owner of a new company by email. The Owner joins, sees their company, and after the administrator asks for its deletion sees the page of a leaving company with the export. The email about the deletion reaches them, and after the cancellation they are back in the workspace.
- **AC-64.16** (AC-51.15) The Owner gets an email that says who started an export; it holds no link.

### Time
- **AC-64.17** The added time of the `e2e` job is measured and reported. Above 15 minutes in total a split is proposed.

## Comparison
| Choice | Practice | Why here |
|---|---|---|
| Stand-in for the provider's HTTP API, not an SMTP catcher | Stripe and AWS users test against `stripe-mock` and LocalStack: the real client, another endpoint. Mailpit and MailHog are the usual choice for products that send by SMTP. | The product sends through Resend's HTTPS API. An SMTP catcher needs a second sender in the product that only tests use, so the real one would stay untested. |
| No setting for the address | Most client libraries offer a base address as a setting. | A setting can be wrong on a server. A fixed pair of test key and test address cannot send a real person's email anywhere. |

(General knowledge, not looked up.)

## Gate decisions
Filled in after the gate review.
