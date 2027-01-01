# Notes for the human

What the agents decided while you were away and you may want to know. Newest first. Nothing here waits for you: the work goes on, and every decision can be changed later. The rule is in `docs/rules/06-gate-decisions.md` §0.

## Before the first real client

- **Legal**: a New Zealand employment lawyer checks every item marked *Legal* below.
- End autonomous mode (`AGENTS.md` §4).

## Bug list 1: email errors (2027-01-01)

- A failed email now says why: email not set up, wrong address, sender domain not verified, key refused, daily or monthly limit, no answer. "Try again" appears only when it can help.
- Your example said "SMTP settings". CoreSuite sends through Resend, so the platform console names `RESEND_API_KEY` and `EMAIL_FROM`, and company members are told to ask their system administrator.
- A candidate who asks for a new link is only told to wait a few minutes, to try again tomorrow, or to contact the person who invited them: that page is public.
- *Privacy*: the log now holds the email provider's full error message, because you asked for full details. Every email address is taken out first. Other errors (database, files) are logged by type and stack only, because their text can quote personal values. Undo: `EmailFailures.LogDetails`.
- There is no "missing template" error, because every email has a built-in wording.

## Bug list 2: less explanatory text (2027-01-01)

- About 40 subtitles and hints are gone. Previews have a "Sample data" badge and a dashed frame; lists nobody can change have a "Read-only" badge.
- Kept on purpose: what cannot be undone, who gets an email, privacy and legal warnings, file limits, and why an action is refused.
- The pages for candidates and for H&S readers are unchanged: they see them once, often on a phone, and need the guidance.
- The rule for new screens is "Copy" in `docs/rules/02-frontend-react.md`.

## New focus (2027-01-01)

- You put new features on hold: first bugs, then a system test, UX, and the AI working process. Slices 57 (sign-up) and 58 (billing) wait until you say so. The macron search is not needed for now.
- The test server can send real emails once you set two secrets (`deploy/README.md`, "Email on a test server"). Use only your own addresses there.
- The old deploy notes were for a server that no longer exists. The plan now has one short list for the test server and one for a future production server.

## Slice 64: A test mailbox for the browser tests (2027-01-01)

- Merged with your approval (pull request #32), not deployed. No screen changed. The agent made the decisions: "Gate decisions" in `docs/slices/64-test-mailbox.md`. To undo: revert the merge; there is no database change.
- The browser tests can now read the emails the app sends, inside the test setup only. They accept invitations and use the product as a second person: a new member, a site supervisor, a member with a custom role and the owner of a leaving company.
- The test setup cannot send a real email or use your real email key. No cost, no outside service, no new package.
- The product has one new rule: one fixed, public test key sends to the test mailbox. Never put `coresuite-e2e-mailbox` in the real `.env` as the email key: no email would arrive, and the start-up entry in the log would say "test mailbox".
- You accepted two SonarCloud warnings that only concern the test setup.
- **Still by hand**: accept one invitation with a real email address before the first customer. Only that proves real delivery.
- *Fixed, older than this slice*: the backup script took the web address of the email service from a setting, so it could have been made to hand the real email key to another server. Nothing used that. The address is now fixed (pull request #34).

## Slice 62: Activating several candidates (2026-12-31)

- Merged with your approval (pull request #30), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/62-bulk-activation.md`. To undo: revert the merge; there is no database change.
- **What HR can do now**: select up to 500 candidates who are ready, see by name who will be activated and who will not and why, activate them, and see by name what happened.
- Each person is saved separately, so one failure does not undo or block the others. The page sends 25 at a time, shows progress and can be stopped. Repeating it is harmless: nobody becomes an employee twice.
- *Legal*: **an activation cannot be undone**, as before, and the check does not look at missing documents or the start date. HR must still check each person's documents first. Whether HR should have to confirm more was not checked by a lawyer.
- If two selected people have the same email address, the first by name who can be activated is activated, and the other is left out with the reason.
- Emails: only people who still miss a mandatory H&S document get a link email. The limit of 80 a day stays, so in a large group some get it days later.
- **Found and fixed, older than this slice**: two activations at the same moment could block each other, and one ended with an error page.
- *Not tested*: nobody has tried it by hand, and the speed was measured on the developer PC only (500 people: about 20 seconds). A server may be slower.

## Slice 59: Global search (2026-12-30)

- Merged with your approval (pull request #27), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/59-global-search.md`. To undo: revert the merge; there is no database change.
- **What everyone can do now**: search from every page of the company workspace, with the button or Ctrl + /. It finds employees, candidates, sites, H&S documents and contract templates, each only for members who may already see them. Site supervisors find only their own people and sites.
- *Privacy*: files of a person are not searched, because a file name can name an illness.
- Former employees and closed candidates are found too, with their status. Among equally good matches, current people come first.
- Only a whole email address finds a person, as in the lists, because addresses are encrypted.
- **Macrons**: "Mahuta" does not find "Māhuta", in the search and in the lists. It can be changed for both; no slice covers it yet.
- *Privacy*: the search text never goes into the address or a log. When someone opens the full list from a search, the browser tab remembers the text in its history entry, as the lists already do.
- What a site supervisor sees in the search is tested in a real browser since slice 64.

## Slice 55: Site supervisors (2026-12-30)

- Merged with your approval (pull request #25), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/55-site-supervisors.md`.
- **What you can do now**: limit a member to some sites, under Members ("Limit to sites") or in the invitation. They then see only the people at these sites: name, position, status, phone, email and emergency contact. They can assign H&S documents to them and email them their H&S links. Members you have now keep the access they have.
- **What they never see**: candidates, contracts, pay, visa, bank and health details, personal files, history. They cannot move people between sites. This holds for every role except Owner, whatever else the role allows; the dialog says so. More can be opened later, one permission at a time.
- *Privacy*, not checked by a lawyer: a person who starts later shows at once with name, position, email and date, but phone and emergency contact only from the first day. A person whose assignment ended, or who left, is not shown.
- *Privacy*: a limited member can email an H&S link but not copy one, because a copied link works for 7 days without a sign-in.
- A limit without any site means that the member sees nobody. An Owner can never be limited, and nobody can limit themselves.
- **Going back after the deploy**: older code would show no people to anyone, not too many. Deploy the newer version again, or restore the backup from before. To undo before the first deploy: revert the merge.
- What a limited member sees is tested in a real browser since slice 64.

## Slice 63: Encrypted notes (2026-12-30)

- Merged with your approval (pull request #23), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/63-encrypted-notes.md`.
- **What changed**: the reasons HR types when it asks a candidate for changes or closes one are encrypted in the database, and so are their copies in the history. Screens, emails and the export are the same, and the same people see the notes.
- **Before the deploy** (*data loss risk*): the first start encrypts the old notes and removes their readable text. After that, the only way back to an older version is the backup from before, and everything entered since is lost. Read "Encrypted notes" in `deploy/README.md` and check that you hold the `DATA_ENCRYPTION_KEY`. To undo before the first deploy: revert the merge.
- The site answers nobody during that change: about 1.5 seconds for 2,000 people on your PC, not measured on a small server.
- *Privacy*: old backups keep the readable notes for up to about 6 months (the backups themselves are encrypted), and emails that were sent stay in the mailboxes.
- *Privacy*: the key is on the same server. This protects a copied database, not a server that somebody took over.
- *Privacy*: the old and new pay amounts in the history of an approval are encrypted too. Still readable in the database: a candidate's pay rate, the names of uploaded files, and the reasons you type as platform administrator. No slice covers these yet.

## Slice 60: Deleting a company that has left (2026-12-30)

- Merged with your approval (pull request #21), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/60-customer-data-deletion.md`. To undo: revert the merge before the first company is being deleted. Later, the older code does not know the status of a leaving company, and going back in the database loses the proofs.
- **What you can do now**: close a company on its page in Platform Admin, with its typed name, a reason from a list and an authenticator code. For 90 days you can cancel and its Owners can still export; nobody else there sees any data. Then its data and files are deleted for good (*data loss, on purpose*). A proof with numbers and ids, without names, remains.
- **A suspended or expired company gets its export when you start its deletion**, or when you activate it again.
- **Accounts that no other company needs are deleted too**, and so are your own notes about the company.
- **Keep the emails "Proof of a deleted company".** They are the third copy of the proof.
- **Restoring a backup**: companies already deleted are deleted again by themselves; companies that were waiting are on hold until you cancel, and a new deletion takes 90 new days. Read "Deleted companies and restores" in `deploy/README.md` before a real restore: a new server also needs the newest list.
- The backups on your computer hold a deleted company for up to about 6 months. The page says so.
- The first company of an installation cannot be deleted, and a company cannot start its own deletion.
- Without `RESEND_API_KEY` no email is sent: then nobody is told, and only the page says it.
- *Legal*, not checked by a lawyer: are 90 days within the purpose; may the ids of the company and the administrator stay in the proof without an end; is "replaced on a schedule" enough for backups; must the contract with a customer name all this?
- A very small gap: if a restore stops the application between the deletion of a company and the writing of its proof, that proof is lost and the company comes back. Nothing is deleted wrongly.
- *Not tested*: the steps to get back a company deleted by mistake, and a company with hundreds of accounts and a very long history.

## Slice 51: Customer data export (2026-12-30)

- Merged with your approval (pull request #19), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/51-customer-data-export-and-deletion.md`. To undo: revert the merge; going back in the database only loses the list of past exports.
- **What an Owner can do now**: download everything the company has in CoreSuite as one ZIP file, with every table as JSON and CSV and all files. It is made during the download and never stored on the server. It needs a new authenticator code, every Owner gets an email, and the view log gets an entry for every person in it.
- **Only the export was built.** Deleting a company that has left is slice 60 (above), encrypting the notes HR types is slice 63 (above).
- *Permission*: Owners can export, Admins cannot. A custom role can get the right only together with all personal details and the view log.
- *Legal*, not checked by a lawyer: the company must keep its own records (wages and time 6 years, tax 7 years), and CoreSuite keeps nothing after it leaves. The periods come from official pages, mostly from search excerpts: `docs/rules/reference/data-retention.md`.
- *Legal*, not checked by a lawyer: your own notes about a company, such as the reason for a suspension, are not in its export. The README in the ZIP says so.
- *Privacy*: a company still cannot delete a single applicant it did not employ. No slice covers this yet.
- An export that ends before its first byte leaves entries in the view log although nothing was sent, and sends no email.
- Known limits: a broken download starts again from the beginning; two slow downloads block a third company until they end; a table over about 30 MB (compressed) fails on a very slow connection; a complete file can in rare cases be listed as "Failed".
- *Not tested*: cancelling a download through the real web server (Caddy), and Firefox.

## Slice 53: Bulk actions for employees (2026-12-29)

- Merged with your approval (pull request #17), not deployed.
- **What HR can do now**: select up to 500 employees (also over several pages and searches) and assign them to a site, assign them H&S documents, or email them their H&S links. Before anything happens, a check names who is left out and why, and says how many people get an email. The agent made the decisions: "Gate decisions" in `docs/slices/53-bulk-actions.md`. To undo: revert the merge; there is no database change.
- **New business rule**: "Email H&S links" leaves out people who got a new link in the last 24 hours, by email or copied by HR. After 24 hours the same action emails them again, as a reminder. The 24 hours are one constant (`HsLinkEmails.QuietPeriod`).
- **Emails to many people take days on the free plan of Resend** (100 a day). H&S link emails now stop at 80 a day and go on the next day, so that sign-in, invitation and candidate emails still go out. 500 people take about a week. Before this slice, everything over the limit ended as "Failed" after about 80 minutes, and password emails stopped too. Nothing needs a paid plan.
- If you ever move to a Resend plan without a daily limit, restart the api. It then learns the new plan from the first ordinary email.
- The 80 are shared by all companies on the server. A company that sends to everyone early in the day can use them up; the others go on the next day.
- *Not proven*: how Resend counts a batch of emails and whether its batch answers carry the daily number is not documented. The code assumes the careful case. No real email was sent.
- **Activating several candidates at once** became slice 62 (above).
- Found, older than this slice and not fixed: with a real Resend key, an api started in Development mode (`dotnet run`, not the Docker stack) may stop with "Cannot resolve scoped service" when it sends its first email. It was seen in a test host only.
- CI: the largest group of backend tests now runs in two halves, because a run hit its limit of 25 minutes. The likely cause was a slow GitHub machine; a hanging test could not be ruled out. CI now stops and names one.

## Slice 56: Expiry warnings (2026-12-29)

- Merged with your approval (pull request #15), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/56-expiry-warnings.md`. To undo: revert the merge commit; the migration changes no data.
- **Visa warning**: 90 days before the expiry date, on the dashboard and as a list filter. The number is one constant (`WorkRights.ExpiryWarningDays`).
- **No email reminder.** Whoever never opens the dashboard is not warned. It can be its own slice.
- *Legal*, not checked by a lawyer: the 90 days come from Immigration New Zealand's advice to apply at least one month before expiry and from what other products do; no official page we found gives employers a number. CoreSuite does not check a visa with Immigration New Zealand, and does not know its conditions (employer, hours, place).
- *Privacy*: only members with both "manage employees" and "personal details" can change the right to work. The history names the changed field, not the value.
- **"Right to work not recorded"** also lists older employees from before the onboarding asked for it, not only imported ones. HR enters it person by person; the import has no column for it.
- **A corrected visa date replaces the old one for good** (data loss). The history says that and when it changed, not what it was. Keep a copy of each visa under Documents. A history of visas would be an own slice, and overwritten dates do not come back.
- *Legal*, not checked by a lawyer: an interim visa has no end date known in advance and can end 21 days after a decline. HR enters the latest possible day; the dialog says that it can end earlier.
- *Privacy*: members without access to personal details can see in the history that a visa expiry date was changed, and when, but not the date.
- The candidate form now refuses a visa expiry date more than 10 years ahead (typing errors).
- Fixed on the way, older than this slice: an open profile form could stay when the page moved to another employee, and save one person's data to the other.

## Slice 54: Importing employees from a spreadsheet (2026-12-29)

- Merged with your approval (pull request #13), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/54-spreadsheet-import.md`.
- **A new way to become an employee.** Until now every employee came from a candidate who signed an agreement and did the H&S induction. An import creates active employees without both. It accepts only people whose start date is today or earlier, and the history says so for each person. Undo before the first import: revert the merge. After an import, neither the database change nor the code can go back to an older version: old code cannot read employees without a candidate.
- **An import cannot be undone in one step.** People are never deleted; someone imported by mistake can only be offboarded.
- *Legal*, not checked by a lawyer: the company must keep its signed agreements itself, the app says so. Also to check: whether moving existing staff records into CoreSuite is a "collection" under privacy principle 3A (in force since 1 May 2026). We assume not.
- **Every worker needs their own email address**, as everywhere in CoreSuite. A company with workers without email cannot import those.
- **Right to work and visa dates are not imported.** HR enters them person by person after the import (slice 56). The dashboard lists imported workers without a right to work until that is done; a visa is watched only once its date is entered.
- **Two additions besides the import**: a dashboard task "Workers missing a mandatory H&S document" (otherwise nobody would notice them; it covers all active workers, so it can also show existing people after a document became mandatory), and set-up step 4 also counts as done once there is an employee.
- Nobody is emailed by the import. HR assigns H&S documents afterwards, in one action for up to 500 people (slice 53). That sends the emails; more than 80 people get them over several days.
- **Who may import**: the four permissions `employees.manage`, `sites.manage`, `sensitive_data.read` and `pay.read` together, because the import chooses the address contracts go to (privacy). Undo: not advised.
- **Security fix outside the import**: a crafted Word file (template, sample) could keep the server busy for half a minute or longer, or use up its memory. Word files far beyond any real contract are now refused (nested deeper than 256 levels, over 300,000 elements, 10 MB of text and markup, or 10,000 merge tags). A template already stored beyond these limits would fail when an agreement is generated; no normal contract comes near them. Upload a simpler file as a new version in that case.
- For slice 51 (export and deletion): employees can exist without a candidate.

## Slice 61: Safe web server log and honest health check (2026-12-29)

- Merged with your approval (pull request #11), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/61-safe-log-and-health.md`.
- Privacy: personal links of candidates and H&S readers could be read in the web server's log after a failed request, and in the api's log and Loki when the database was busy. New entries no longer hold them.
- Old entries: the next deploy replaces the containers, and their logs go with them; Loki deletes after 7 days. A local stack keeps its old entries until its containers are recreated.
- Links that were logged stay valid until they expire. No server runs, so I replaced none. If a server with real people ever ran an older version, send those people new links.
- `/api/health` now answers 503 when the database is down. Nobody is told until the outside check is switched on (`deploy/README.md`, "Check from outside").
- Do not use `/api/health` to restart containers: a database outage would then restart the api again and again.

## Slice 35: Custom roles (2026-12-29)

- Merged with your approval (pull request #9), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/35-custom-roles.md`.
- Who manages candidates must also hold personal details, health answers and pay rates. Reason: the invited address gets a link that opens all of them. Undo: remove the entry in `PermissionRules.Needs`. (privacy)
- Changing an employee's email needs `pay.read` and `sensitive_data.read`, because contracts are sent there. (privacy)
- A member can only be changed or removed by someone who holds every permission of that member's role.
- AC-31.20 (inviting without seeing pay) can no longer be reached by a stored role.
- Only an Owner manages roles; an Owner can create a role that may.

## Slice 52: Paged lists (2026-12-29)

- Merged with your approval (pull request #7, #10), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/52-paged-lists-and-global-search.md`.
- Searching by a part of an email address no longer works; a whole address does. Addresses are encrypted, and matching parts would need weaker protection or decrypting everyone on each search. Undo: not advised.
- The web server wrote the full address of failed requests to its error log. With search on the server that could hold names, so everything after the "?" is now left out (privacy).
- "Assign employee" on a site no longer offers people who have left; the server refused them before.
- Global search became slice 59 (above).

## Slice 50: Alerts and outside check (2026-12-29)

- Merged with your approval (pull request #6, #8), not deployed. The agent made the decisions: "Gate decisions" in `docs/slices/50-alerts-and-outside-check.md`.
- Alerts are emailed to `ADMIN_EMAIL` through your Resend account, as soon as `RESEND_API_KEY` and `EMAIL_FROM` are set. This also applies to a local stack with a real key. Undo: remove the `GF_SMTP_*` lines in `docker-compose.yml`.
- After the first deploy, send a test message from Grafana (`deploy/README.md`, "Alert emails"). Only that proves delivery.
- The outside check is built and off. To switch it on: `deploy/README.md`, "Check from outside" (a GitHub environment, a new SSH key, five secrets, one variable).
- Privacy: GitHub gets an SSH key that can only list the names, sizes and checksums of the encrypted backups. When the check is on, its failed runs are public, without names or addresses.
- GitHub switches the check off after 60 days without activity in the repository.
- New container `node_exporter` for the disk metric: about 5 MB used, 64 MB limit. The limits now add up to about 3.8 GB of the server's 4 GB.
- The slow-response alert now needs 20 requests in 10 minutes, so that one slow PDF does not send an email.

## Slice 49: Closing a candidate after signing (2026-12-29)

- HR can close a candidate who signed, with one of three outcomes. Merged with your approval (pull request #5), not deployed. To undo after the merge: revert the merge commit; undoing the migration deletes the recorded outcomes (*data loss*).
- *Legal*, not checked by a lawyer: someone who accepted an offer already counts as an employee in New Zealand (Employment Relations Act 2000, sections 5 and 6). The app only records what happened and never says that the agreement ended. The law text was read in search results, not on the official page.
- *Legal*: "a condition was not met" is only safe when the signed agreement states that condition. The sample agreement now has a heading for it; a company's own template must be checked.
- *Privacy*: everyone who can open the candidate sees the outcome and the note, for example "right to work". The chosen condition is stored encrypted. Notes are encrypted since slice 63; for "another condition" the note names it.
- Closing cancels an unsent "onboarding complete" email, and the candidate can no longer download the signed documents. HR sends copies when asked.
- Fixed on the way: HR could overwrite the signed agreement PDF of a candidate with an upload (possible since slice 14).
- `node scripts/e2e.mjs` now also works from a git worktree.
- The decisions are in "Gate decisions" in `docs/slices/49-closing-after-signing.md`; you approved none of them.

## Slice 48: First-run set-up and work flow (2026-12-29)

- Merged and pushed by the agent, not deployed. To undo: revert merge commit 6600692; there is no migration.
- *Legal*: H&S declarations signed without documents before this slice keep the old sentence "I have read ... the documents above".
- If the "Discard changes?" dialog cannot load, the browser's own box asks and preselects "OK" (discard).
- Grafana's port can be moved with `GRAFANA_PORT`; the browser tests take a free port by themselves.
- 13 of 22 decisions passed without you: "Gate decisions" in `docs/slices/48-first-run-setup-and-work-flow.md`.
