# HRMS Project — Phase 1 Business Baseline (Distilled)

## 1. Product Goal & Scope
- **Goal**: Internal Employee Onboarding & Offboarding Management System for a single oZ business (Phase 1 MVP).
- **Users**:
  - **Administrator**: Full operational control (candidates, employees, documents, contracts, H&S, sites, offboarding).
  - **Candidate**: External access via unique, expiring token link (no login account required) to submit info & upload docs.
  - **Employee**: Minimal self-service access (or Admin-recorded acknowledgement in MVP—confirm per slice) to view/acknowledge H&S docs.
- **Explicitly Out of Scope (Phase 1)**: Xero/Payroll integration, SMS, Client/Site external portal. (E-signatures and auto contract generation were moved into scope on 2026-12-07, see §7; multi-tenancy on 2026-12-16, see §14.)

---

## 2. Core Domain Model (8 Entities)
1. **Candidate**: External applicant (`Draft`, `Submitted`, `PendingReview`, `ChangesRequested`, `Approved`, `Rejected`).
2. **Employee**: Converted from an `Approved` Candidate (`OnboardingInProgress`, `Active`, `OffboardingInProgress`, `Inactive`). iinks 1:1 back to `CandidateId` (avoid duplicating raw submission history).
3. **Site**: Physical work location (`Id`, `Name`, `Address`, `IsActive`).
4. **EmployeeSite**: Explicit Many-to-Many join entity (`EmployeeId`, `SiteId`, `StartDate`, `EndDate`, `RoleAtSite`, `IsActive`).
5. **Document & DocumentType**: Polymorphic or explicit FK links to `Candidate`, `Employee`, `Contract`, or `HSDocument`. Metadata stored in DB; binary files stored via `IFileStorageService` (local volume in Docker, swappable to S3/R2).
6. **Contract**: Employment contract PDF lifecycle (`Draft`, `ReadyToSend`, `Sent`, `Signed`, `Cancelled`, `Expired`). Stores unsigned PDF ref + signed PDF ref.
7. **HSDocument**: Health & Safety policy document with explicit `Version` number.
8. **HSAcknowledgement**: Tracks `(EmployeeId, HSDocumentId, DocumentVersion, Status [Pending/Acknowledged], AcknowledgedAt)`.
9. **AuditLog**: Records critical state transitions, approvals, and document uploads.

---

## 3. Non-Negotiable Business Invariants
1. **Manual Gate on Conversion**: Candidate submission NEVER auto-creates an active Employee; requires explicit Admin `Approve` + `Convert` action (idempotent: 1 Candidate -> max 1 Employee).
2. **Decoupled Statuses**: `Employee.LifecycleStatus`, `Contract.Status`, and `HSAcknowledgement.Status` MUST remain separate entities/fields. Uploading a file NEVER auto-marks it as signed or acknowledged.
3. **Version-Strict H&S**: Updating an `HSDocument` increments its version and requires a new `HSAcknowledgement` record; prior acknowledgements remain tied to the older version.
4. **Many-to-Many Sites**: Never put a single `SiteId` on `Employee`. Always use `EmployeeSite` and retain historical rows.
5. **No Hard Deletes on Offboarding**: Offboarding transitions Employee to `Inactive`, sets `EndDate`, deactivates active `EmployeeSite` rows, and preserves all historical records.

---

## 4. Email Delivery (added 2026-12-06)
Outgoing email (candidate submission links, contract PDFs, H&S acknowledgement links) is sent through the Resend email API instead of SMTP, for production reliability, speed, and per-message delivery tracking (in the Resend dashboard). Email stays optional: without a Resend API key the application runs with email switched off, as today without an SMTP host.

---

## 5. Email Template Management (added 2026-12-06)
Admins edit the wording of the emails the application sends without a code change. Predefined templates ship with the product (employee onboarding invitation, employee notification, and a default template); each one is edited in the admin UI, can be previewed, and can be reset to its predefined wording.

---

## 6. Managed Deployment Secrets (added 2026-12-06)
Production runtime settings and secrets (domain, database password, initial admin account, data encryption key, Resend email settings) are managed in one place, GitHub Environment secrets, and written to the server by the deploy pipeline, instead of being edited by hand on the VPS. The server can then be rebuilt from the repository and GitHub alone, secret changes are audited, and rotating a value is a redeploy. Secret values never appear in logs, command lines or the repository.

---

## 7. NZ Labour-Hire Onboarding & Compliance (added 2026-12-07)
Source: `docs/NZ_ONBOARDING_COMPLIANCE_SPEC.md` (ERA 2000, CCLA 2017 Part 4, HSWA 2015, Privacy Act 2020, IRD payroll rules). Candidates for food-manufacturing and warehouse roles complete onboarding on their phone through one magic link: personal, right-to-work, NZ tax/KiwiSaver/bank and hygiene details; an employment agreement generated from a versioned Word template and signed electronically with a CCLA-grade audit trail; and an H&S induction with a version-bound quiz. HR then verifies and activates the worker.

Decisions (human, 2026-12-07; they amend §1-§3 where they conflict):
1. **E-signatures and automatic contract generation are in scope.** SMS stays out of scope.
2. **The candidate record is the onboarding record.** Its status covers the whole journey: `Draft` -> `Invited` -> `DetailsSubmitted` -> (`PendingReview`) -> `ContractReady` -> `ContractSigned` -> `ReadyForActivation` -> `Active`, plus `Expired` and `Rejected`. The spec's `HS_COMPLETED` is not a resting state and is dropped. "Request changes" stays: `PendingReview` -> `DetailsSubmitted` reopens step 1.
3. **Contracts keep their own small state machine** (existing employees still get renewals and amendments in the app, §2.6). The onboarding status moves only as a consequence of contract events (generated -> `ContractReady`, signed -> `ContractSigned`) in the same transaction, so the two never disagree.
4. **"Activate Worker" creates the employee directly** (already `Active`) for new onboardings, replacing the separate Approve + Convert steps; it stays a manual, idempotent admin action (§3.1).
5. **H&S is locked per invite as a set**: the current version of every active mandatory H&S document at invite time; later versions never change an in-flight onboarding. Existing employees keep the H&S link flow for new versions.
6. **Word templates and PDFs**: `.docx` merge with `DocumentFormat.OpenXml`, `.docx` -> PDF conversion in a Gotenberg sidecar container behind an interface, PDF stamping with PDFsharp, in-browser PDF rendering with `pdfjs-dist` (packages approved 2026-12-07).
7. **Retention**: nothing is hard-deleted, which meets the ERA 6-year minimum; no purge job. Exception since slice 60: a whole company that left, 90 days after the request; its employer keeps the records from the export.

Delivered as slices 10-17 (`docs/slices/10-*.md` ... `17-*.md`).

---

## 8. Observability: Metrics, Logs and Alerts (added 2026-12-11)
The operator can see how the running system behaves without logging on to the server: request rates, errors and response times, .NET runtime health and email delivery as metrics; the API's logs in one searchable place; and alerts when the API goes silent or starts failing. The stack is OpenTelemetry in the API (the vendor-neutral standard; the built-in `ILogger` stays, no Serilog), Prometheus for metrics, Loki for logs and Grafana for dashboards, log search and alerts, all self-hosted in the same Compose stack (no managed cloud service, no Redis). Traces (Tempo) are out of scope. Logs carry ids only, never tokens or personal information (Privacy Act 2020, as §7). Every container's Docker log is size-capped so logs cannot fill the disk.

Decisions (human, 2026-12-11): one slice delivers metrics and logs together (they share the OpenTelemetry setup, Grafana and the Compose changes); Loki through OpenTelemetry, no Serilog.

Delivered as slice 18 (`docs/slices/18-observability.md`).

## 9. Public Rate Limits per Link (added 2026-12-12)
The public portal's rate limits are counted per client IP today (lookups 30, uploads 10, writes 120 per minute). Many real candidates share one IP: a group onboarding on a site's Wi-Fi, or phones behind a mobile carrier's NAT, so ten candidates uploading in the same minute are refused. Every public request carries a 256-bit link token, so the limits should be counted per link, with a separate, higher per-IP cap that still stops a flood of made-up tokens.

Raised by the human, 2026-12-12, after a flaky E2E upload (CI run 48915540038). To be delivered as slice 19 (`docs/slices/19-public-rate-limits-per-link.md`).

## 10. Starter Content: Email Sign-off and Sample Templates (added 2026-12-12)
Every email is wrapped in the shared *Default* layout, which today holds only the greeting (`Hello {{Name}},`). Emails that carry a personal link asking for IRD, bank and health details end without a sign-off or a line saying who sent them and why, which looks like phishing to recipients and spam filters. The seeded *Default* layout gains a sign-off and a short "why you received this" footer; admins can still edit it.

A fresh install has no contract or H&S templates, and admins have to guess what a valid upload looks like (merge tag syntax, mandatory tags). The system offers a downloadable sample for each, clearly marked as a sample that is not legal or H&S advice. Samples are never seeded or activated: an employment agreement must meet the Employment Relations Act and H&S documents must describe the actual site (Health and Safety at Work Act 2015), so wording shipped by the system must not be used for real candidates unreviewed.

Raised by the human, 2026-12-12, after reviewing the email templates. To be delivered as slice 20 (`docs/slices/20-starter-content.md`).

## 11. UI/UX Redesign (added 2026-12-13)
The admin UI works but reads as a raw CRUD tool: flat hierarchy (labels, values and metadata look alike), many similar white and grey surfaces, inconsistent headings, and status colours chosen per page (eight separate badge components, a card style copied 28 times, theme variables unused). Every page is redesigned to one design system so the product feels like a coherent, professional commercial HRMS for its real users: HR admins of a small New Zealand labour-hire business (about 20 casual workers) working in it daily.

The approved prototypes, tokens and component rules are in `docs/design/` (human, 2026-12-13). Constraints: no business logic, schema or permission change; no existing feature or workflow removed; routes kept; responsive behaviour kept; no new dependency unless a slice's Phase 1 asks for it. API contracts change only where a slice's ACs say so (the dashboard's task counts). No list gains pagination at this size; the email outbox keeps the server-side pagination it already has.

Decisions (human, 2026-12-13): every page is redesigned, including the public candidate and H&S portals; the employee detail page shows all sections without tabs; the dashboard becomes an operational workspace without trend charts; no new pagination.

To be delivered as slices 21-25 (`docs/slices/21-design-system-and-shell.md` to `25-public-portals-redesign.md`): the design system and shell first, then people, the dashboard, the remaining admin screens and the public portals (five slices instead of seven: human, 2026-12-13).

## 12. Rehire and Person Identity (added 2026-12-14)
Casual and site-based workers often leave and come back. Today a person who has been offboarded can never be onboarded again: an `Inactive` employee keeps their email forever, and a new candidate with that email is refused. Rehiring must be possible: the returning person goes through the candidate flow again (a new employment agreement, a fresh right-to-work check and current bank and tax details are needed anyway) and becomes a new employee record linked to their earlier one. A person still employed (not `Inactive`) cannot be onboarded a second time.

After an employee's email is changed, their original candidate record still holds the old address and blocks it for new candidates, so one person holds two addresses. The candidate record stays as evidence of what was submitted and is never rewritten; once it has become an employee, the employee record alone stands for the person's current email.

Assignment end dates are facts the business plans ahead (the end of a project, a rotation to another site), so an end date may lie in the future and takes effect on that date. An offboarding date cannot lie before the employee's start date.

Raised by the human, 2026-12-14, after using the offboarding and candidate screens. To be delivered as slices 26 (rehire and one email per person, `docs/slices/26-rehire-and-person-identity.md`) and 27 (dates, `docs/slices/27-assignment-and-offboarding-dates.md`): split at Gate 1b (human, 2026-12-14).

## 13. Masking Personal Details on Admin Pages (added 2026-12-15)
The admin candidate and employee pages show every personal detail in full; anyone looking over the admin's shoulder, or at a screenshot or screen share, sees all of it. Three display levels apply: L1 (names, emails, phone numbers, work history) stays visible; L2 (IRD number, bank account, date of birth, address, visa expiry, signer IP) is partly masked; L3 (health declarations; the app stores no medical records or criminal record details) is hidden, showing only its completion status. L2 and L3 are masked by default and the admin reveals them on purpose, card by card, when the work needs them (payroll set-up, a health follow-up).

This is display masking: the API still returns the full values to the signed-in admin (human decision, 2026-12-15; server-side masking with an audited reveal endpoint was offered as the root-cause option and not chosen for now). The candidate's own portal is unchanged: it already masks a finished candidate's summary on the server (AC-11.12).

Raised by the human, 2026-12-15, before public screenshots of the product. Delivered as slice 28 (`docs/slices/28-pii-masking.md`).

## 14. Multi-Tenancy, Roles and Members (added 2026-12-16)
Other companies want to use the product. It becomes a service for several customers (tenants) on one installation: each company sees only its own people, documents, templates, emails and history, manages its own members, and decides what each of them may do. The existing business becomes the first tenant and notices no change. This replaces the single-business scope of §1.

Decisions (human, 2026-12-16):
1. **One shared database**, with every business record marked with its tenant. The application filters by tenant, and PostgreSQL row-level security enforces it a second time.
2. **Users are global and can belong to several tenants**, with one role in each. The tenant of a request is checked against membership every time, so a removal applies at once.
3. **Tenant status** is `Trial`, `Active`, `PastDue`, `Suspended` or (since slice 60) `Leaving`, which is closed like `Suspended` except for the export and ends with the deletion of the company, with an optional expiry date, checked in one central place. `PastDue` keeps access and shows a warning. `Suspended` or expired blocks members; portal links show a neutral "contact your employer" page, and emails wait and are not deleted. Billing, payment webhooks, subscription plans and jobs that expire tenants are out of scope.
4. **System roles**: `Owner` has every right; `Admin` does all HR work and manages members; `Member` reads HR data without sensitive details. Tenants can add their own roles. The server withholds sensitive details (L2 and L3 of §13) from anyone without the permission; for everyone else the display masking of §13 stays.
5. **The same person can work for two tenants**, with separate records and no hint to either. The one-email rules of §12 apply inside one tenant.
6. **The platform administrator** creates and suspends tenants and has no access to their HR data. The first administrator account holds both rights: platform administrator and `Owner` of the first tenant.
7. **Reuse**: ASP.NET Core Identity and OpenIddict stay. Tenant handling uses the official `Finbuckle.MultiTenant` NuGet packages (marked Apache 2.0 on NuGet), pinned to an exact 10.x version that may be raised for fixes, not v11 or later.
8. **Backup first**: automatic backup and a tested restore are delivered before any tenant change reaches production.
9. **Two-factor sign-in** is required for owners and platform administrators before the first outside customer.

Launch checklist, before the first outside customer:
- Backups run every day, and a restore has been tried (slice 36). Decide again whether one copy on the operator's own computer is enough.
- Alerts reach a person: today Grafana shows them and notifies nobody (AC-18.13). A check from outside reports when the site is down or backups stop.
- The server has room: container limits already add up to 3.75 GB of 4 GB.
- A log of who viewed sensitive details (personal details, health answers, pay rates and personal files): who, whose record, which group and when, never the values. Slice 41. (Added: human, 2026-12-17.)
- A written way to export a customer's data and to delete it when they leave.
- Terms, a data processing agreement, a plan for data breaches, and a lawyer's review, including where the data is hosted.
- One invitation accepted by hand with a real email address, for a new and for an existing account.
- A full rehearsal with a made-up second company.

To be delivered as slices 29-42 (`docs/slices/`), in this order: 36 backup and restore, 29 tenants and access, 39 tenant data isolation, 30 tenant isolation in the database, 37 tenant status and screens, 31 roles and permissions, 40 withholding sensitive details, 41 log of who viewed sensitive details, 32 account security and two-factor sign-in, 33 invitations and members, 34 platform administration, 42 recovery and company name. Then the launch checklist and the first customer; 35 custom roles follows when a customer needs it. (Order: human, 2026-12-16; 39 split from 29, and 40 from 31, human, 2026-12-17; 41 added, human, 2026-12-17; 38 merged into 32 and 42 split from 34, human, 2026-12-18.)

## 15. On-Demand Test Servers with Terraform (added 2026-12-23)
There are no real users yet, and the production VM was deleted to save money. The human wants to bring the app online only for manual tests and verification, pay as little as possible, and delete everything afterwards, using the industry practice for this: infrastructure as code with Terraform, automated in GitHub Actions.

Decisions (human, 2026-12-23):
1. **Azure only**, one fixed region chosen by the human. The server keeps the free Azure host name (`<label>.<region>.cloudapp.azure.com`), so the name, and with it `DOMAIN`, stays the same for every new server while the label and region stay the same.
2. **Cheap by default**: a Spot VM (Azure may take it back at short notice), with a switch to use a regular VM; a Standard HDD disk; a nightly shutdown; a monthly budget that emails the human.
3. **A fresh, empty database on every test server.** Nothing is restored from backups; real data never goes to a test server.
4. **Prices are a report, not an automatic choice**: a script ranks regions by price from the public Azure Retail Prices API, and the human fixes the region. Industry practice chooses a region on purpose (data residency, latency) and keeps it; production's region is decided with the lawyer's review of the launch checklist (§14).
5. **New tools approved**: the Terraform CLI with the `azurerm` provider (pinned versions, lock file committed) and Infracost (cost of a Terraform change shown on pull requests). No new NuGet or npm package.
6. **Two slices**: first Terraform run by hand from the human's computer (43), then the automation in GitHub Actions (44).

To be delivered as slices 43 and 44 (`docs/slices/`), in this order, before the remaining launch checklist work. (Human, 2026-12-23.)

## 16. Workspaces, Navigation and User Flows (added 2026-12-28)
A review of the screens and the code (the app was not run for it) found that single screens work well, but the ways between them do not. Platform administration sits in the company menu. Dashboard tasks open pages that cannot resolve them. A candidate who drops out, or whose email was mistyped, can be neither closed nor corrected. A new company gets no guidance.

Decisions (human, 2026-12-28):
1. **Three areas**: the company workspace (`/app`), the platform console (`/platform`) and the public portals (`/onboard` for candidates, `/hs` for the H&S documents of employees). Each has its own layout and guard. This replaces "routes kept" in §11; old links keep working through redirects.
2. **The platform administrator opens only companies they are a member of.** §14 decision 6 stays: the platform right gives no access to HR data. Support access to a customer's workspace would need its own slice.
3. **The platform console starts with Companies only**, without placeholder pages. Billing and a screen for platform administrators stay out of scope.
4. **Employees keep their name**; they are not called "Workers". Roles are given on the Members page until custom roles are needed (slice 35).
5. **Closing a candidate**: before signing, HR closes the record with a reason. After signing, HR records one of three outcomes: the candidate withdrew, a condition of the offer was not met, or the record was entered in error or twice. There is no outcome for "the company changed its mind", because withdrawing an accepted offer can be unlawful in New Zealand. A lawyer checks this rule before slice 46 is designed.
6. **No active mandatory H&S document**: inviting a candidate shows a warning and is not blocked.

Not planned: global search, a notification centre, saved views, bulk actions.

To be delivered as slices 45-48 (`docs/slices/`), in this order: 45 separate workspaces, 46 candidate and offboarding corrections, 47 navigation and dashboard links, 48 first-run set-up and work flow. 45 comes first so that later slices do not build on URLs that are about to move.

Change (human, 2026-12-28): closing a candidate after signing moves from slice 46 to its own slice 49, because only that part waits for the lawyer's check. Slice 46 is designed without it; slice 49 comes once the check is done.

Change (human, 2026-12-29): slice 49 no longer waits for the lawyer. It is built with cautious wording, and a lawyer checks it before the first real client (`docs/human-notes.md`).

## 17. Product Direction: 10 to 200 Workers (added 2026-12-28)
CoreSuite becomes an easy-to-use SaaS product for New Zealand companies with 10 to 200 workers. This replaces the size of about 20 workers assumed in §11. Slice 47 continues unchanged.

Decisions (human, 2026-12-28):
1. **Size**: every screen and query works for a company with 200 current workers and the records of former workers and candidates that build up over the years. "No new pagination" (§11) no longer applies.
2. **Now planned**: global search and bulk actions, which §16 listed as "Not planned". A notification centre and saved views stay unplanned.
3. **Order**: launch safety first; then daily work at 200 workers; then delegation; then warnings ahead of time; then self-service sign-up and billing, once a few customers have been set up by hand.
4. **UX**: the design of each screen includes a short comparison with established products (for example BambooHR, Employment Hero, Linear): which pattern they use and why we follow it or not. Patterns are compared; designs, texts and assets are not copied.
5. **Payroll is integrated, not built.** Which product comes first, and whether timesheets and leave belong in CoreSuite, is not decided and has no slice.
6. **Routine gate decisions** follow a written policy and are challenged by a reviewer sub-agent (`docs/rules/06-gate-decisions.md`), on trial in slice 48.

Slices, in delivery order after 48 (49 comes when the lawyer's check is done): 50 alerts and outside check, 51 customer data export and deletion, 52 paged lists and global search, 53 bulk actions, 54 spreadsheet import, 35 custom roles, 55 site supervisors, 56 expiry warnings, 57 sign-up and trial, 58 subscriptions and billing.

Change (agent, autonomous mode, 2026-12-29, slice 54): an employee is created by activating a candidate **or by a spreadsheet import** of people who already work for the company. This extends §2 (item 2) and §3 (item 1). The import is an explicit admin action, never automatic, and creates the employee without a candidate, a signed agreement or an H&S acknowledgement; the history records that.

Change (agent, autonomous mode, 2026-12-29, slice 56): HR can enter and correct an employee's right to work and visa expiry date, which were read-only after the activation. The dashboard warns 90 days before a visa expires and lists current workers without a recorded right to work. There is no email reminder.

Change (agent, autonomous mode, 2026-12-29, slice 53): bulk actions start with employees: assign a site, assign H&S documents, email H&S links. Activating several candidates became slice 62. Emails in the background respect the daily limit of the email provider's free plan, so no paid plan is needed.

Change (agent, autonomous mode, 2026-12-30, slice 51): slice 51 is the export only. Deleting a company that has left became slice 60, and encrypting the notes HR types slice 63. The company, not CoreSuite, must keep its records; the periods and their sources are in `docs/rules/reference/data-retention.md` (not checked by a lawyer).

Change (agent, autonomous mode, 2026-12-30, slice 55): a member, whatever their role, can be limited to chosen sites. A limited member sees only people with an active or planned assignment there, and may assign H&S documents to them and email them their H&S link. Candidates, contracts, pay, personal details, history and settings stay closed to them. An owner is never limited, and no site means nobody (privacy points not checked by a lawyer).

Change (agent, autonomous mode, 2026-12-30, slice 59): global search covers employees, candidates, sites and the titles of H&S documents and contract templates, each only with its own `read` permission. Files of a person are not searched, because a file name can hold health details.

Change (agent, autonomous mode, 2026-12-30, slice 62): up to 500 candidates who are ready can be activated in one step, after a check that names everybody. The rules are those of the single activation, and each person is activated or refused on their own. The check does not look at the documents of a person; HR still does that on their page.

Launch steps for the human that are not slices: terms, data processing agreement, data breach plan and the lawyer's review (§14), and a decision on a larger server, because the container limits already add up to 3.75 GB of 4 GB.
