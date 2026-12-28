# CoreSuite: NZ onboarding and compliance platform

A web application that takes a New Zealand labour-hire worker from invitation to active employee: their personal, right-to-work, tax and bank details, an employment agreement they sign electronically, and a Health & Safety induction with a quiz. The worker completes it all on their phone through one link, without creating an account.

**Built with:** .NET 10 · ASP.NET Core · EF Core · PostgreSQL · React 19 · TypeScript · Docker Compose · GitHub Actions · OpenTelemetry · Prometheus · Loki · Grafana

> **Status:** an independent portfolio project that I built and maintain with AI coding tools (see [How it was built](#how-it-was-built)). Every name, email address and document in the repository is test data. The workflows are designed with reference to New Zealand employment, privacy and health and safety legislation, as documented in the [compliance specification](docs/NZ_ONBOARDING_COMPLIANCE_SPEC.md). The project has had no independent legal review or security assessment, and should not be treated as evidence of legal compliance or as legal advice.

[The problem](#the-problem) · [Workflow](#the-onboarding-workflow) · [Screenshots](#screenshots) · [Architecture](#architecture) · [Testing](#testing-and-quality) · [Getting started](#getting-started) · [How it was built](#how-it-was-built)

## The problem

Labour-hire agencies place workers in food-manufacturing plants and warehouses at short notice. Onboarding each worker often means:
- PDF forms;
- IRD and bank numbers sent by email;
- a printed contract;
- an H&S briefing recorded in a spreadsheet.

That is slow, it scatters sensitive personal data across inboxes, and it leaves weak evidence when someone later asks *who signed which version of the agreement or the H&S policy, and when*.

CoreSuite replaces this with one guided flow, and keeps an auditable record of each step.

**Users**
- **HR administrators** sign in to the admin app. They invite candidates, review submissions, activate workers, and manage employees, sites, contract templates, H&S documents and email wording.
- **Candidates and employees** use a secure, expiring link. They never create an account or a password.

## The onboarding workflow

```mermaid
flowchart LR
    A[HR invites candidate] --> B[Candidate fills in details<br/>and uploads documents]
    B --> C{Needs review?}
    C -- yes --> D[HR approves,<br/>requests changes or rejects]
    C -- no --> E
    D --> E[Agreement generated<br/>from Word template]
    E --> F[Candidate signs<br/>electronically]
    F --> G[H&S induction:<br/>read, quiz, sign]
    G --> H[HR activates worker]
```

1. **Invite.** HR creates the candidate and the system emails a link that is valid for 7 days. The contract template version and the current mandatory H&S documents are locked for this candidate, so later edits don't change an onboarding in progress.
2. **Submit details.** The candidate fills in a four-step mobile wizard: identity, right to work, tax/KiwiSaver/bank, and health. They upload their documents. Some submissions, such as one with no pay rate, go to HR for review.
3. **Sign the agreement.** The agreement is generated from a Word template and converted to PDF. The candidate signs by drawing a signature or typing their legal name. The signed PDF gets a certificate page, and the system stores the signing time, IP address and SHA-256 hashes of both files.
4. **H&S induction.** The candidate reads each mandatory document, passes its short quiz, and signs a declaration that records each document version and file hash.
5. **Activate.** HR activates the worker in one action. That creates the employee record and moves over their documents, contract and H&S acknowledgements.

After activation, HR uses the admin app to:
- manage the employee's **site assignments** (many-to-many, with start and end dates and full history);
- send **renewal contracts**, which are uploaded rather than e-signed;
- issue **links to acknowledge new H&S document versions**;
- **offboard** the employee, which ends their assignments and keeps all records.

The **dashboard** shows the review and activation queues, the headcount per site and recent activity.

## Screenshots

Taken from the test deployment on an Azure VM, with test data. The address bar keeps the Azure domain but hides the host name; email addresses and personal links are redacted.

**Admin app**

| Dashboard | Candidate review |
|---|---|
| ![Dashboard with workforce counts, site allocation and recent activity](docs/screenshots/web/dashboard.png) | ![Candidate record with the onboarding progress bar and submitted details](docs/screenshots/web/candidate-detail.png) |
| **Employee record** | **H&S document with quiz** |
| ![Employee record with site assignments, contracts and H&S acknowledgements](docs/screenshots/web/employee-detail.png) | ![H&S document with its quiz and version history](docs/screenshots/web/hs-document-detail.png) |

**Emails the candidate receives on their phone**

<p>
  <img src="docs/screenshots/email/01-invitation.jpg" alt="Invitation email with a personal link" width="190">
  <img src="docs/screenshots/email/02-agreement-ready.jpg" alt="Email saying the employment agreement is ready to sign" width="190">
  <img src="docs/screenshots/email/04-signed-pdf-certificate.jpg" alt="Signed agreement PDF with its Certificate of Completion" width="190">
  <img src="docs/screenshots/email/05-onboarding-complete.jpg" alt="Onboarding complete email with the signed documents attached" width="190">
</p>

**The candidate portal on a phone**

<p>
  <img src="docs/screenshots/portal/01-your-details.jpg" alt="Portal step 1: the candidate's legal name, date of birth and address" width="190">
  <img src="docs/screenshots/portal/02-right-to-work.jpg" alt="Portal step 2: right to work status and proof upload" width="190">
  <img src="docs/screenshots/portal/05-review-and-submit.jpg" alt="Portal step 5: review all details before submitting" width="190">
  <img src="docs/screenshots/portal/06-onboarding-complete.jpg" alt="Onboarding complete page with the signed documents to download" width="190">
</p>

**Grafana dashboard for the API**

![Grafana dashboard with request rate and p95 latency by route, 5xx ratio, runtime memory, emails sent and failed, and API logs](docs/screenshots/observability/grafana-dashboard.png)

**SonarCloud analysis of `main`**

![SonarCloud summary for main: quality gate passed, A ratings for security, reliability and maintainability, 94.5% coverage and 0.3% duplication](docs/screenshots/quality/sonarcloud-summary.png)

<details>
<summary>More screenshots</summary>

| | |
|---|---|
| ![Candidate list with the new candidate form](docs/screenshots/web/candidates.png) | ![Employee list](docs/screenshots/web/employees.png) |
| ![Contract template upload with a merged preview](docs/screenshots/web/contract-templates.png) | ![H&S document upload with the quiz editor](docs/screenshots/web/hs-documents.png) |
| ![Sites list](docs/screenshots/web/sites.png) | ![Site detail with assignments](docs/screenshots/web/site-detail.png) |
| ![Email templates list](docs/screenshots/web/email-templates.png) | ![Email template editor with a preview](docs/screenshots/web/email-template-detail.png) |
| ![Email outbox](docs/screenshots/web/email-outbox.png) | ![Signed agreement email with the PDF attached](docs/screenshots/email/03-agreement-signed.jpg) |
| <img src="docs/screenshots/portal/03-tax-and-bank.jpg" alt="Portal step 3: IRD number, tax code, KiwiSaver and bank account" width="190"> | <img src="docs/screenshots/portal/04-health-declarations.jpg" alt="Portal step 4: health declarations" width="190"> |

![Grafana Explore with the API's structured logs in Loki](docs/screenshots/observability/grafana-loki-logs.png)

</details>

## Engineering highlights

| Area | What was done | Why |
|---|---|---|
| Architecture | A modular monolith in vertical slices, with module boundaries enforced by architecture tests | Designed for a small team and deployment on a 4 GB VM. Most operations span several areas in one transaction, so microservices would add cost without benefit. |
| Workflow | Explicit state machines for onboarding, employees, contracts, acknowledgements and the email outbox. A status changes only through a defined transition. | Ten onboarding states and several actors; ad-hoc status checks drift apart |
| Data integrity | Row locks, PostgreSQL advisory locks and partial unique indexes. Activation is idempotent. | Double clicks, two tabs, or an admin and a candidate acting at once must not create two employees or half-finished onboardings |
| Domain model | Separate Candidate and Employee records. Site assignments as a join entity with history. Append-only versions for contract templates and H&S documents. | Evidence must show exactly what a person submitted, signed or acknowledged |
| Integrations | Resend for email, using a transactional outbox with retry for background emails. Gotenberg for Word to PDF. OpenXML and PDFsharp for document generation. All behind interfaces. | A background email is saved in the same transaction as the change that triggers it, so it is not lost if the change commits, and it is retried with back-off if the provider is temporarily unavailable. Delivery is not guaranteed: after five failed attempts the email is marked failed for an admin to retry. Providers can be swapped. |
| API | REST with an OpenAPI document generated at build time. The frontend's TypeScript types are generated from it, and CI fails if either is stale. | Frontend and backend can't drift apart |
| Security and privacy | OpenID Connect with PKCE for admins; hashed, expiring link tokens for candidates. Personal fields and uploaded files are encrypted with AES-256-GCM. Upload signature checks and rate limits. Log entries are designed to carry ids, IPs and reasons rather than personal data, and an integration test checks a full onboarding journey for leaked tokens, names and emails. | The system holds IRD numbers, bank accounts, visas and health declarations |
| Operations | Docker Compose with per-container memory limits, Caddy for TLS, GitHub Actions CI with a manual deploy, OpenTelemetry metrics and logs in Prometheus, Loki and Grafana, with alert rules | Designed to run, and be troubleshot, on one inexpensive VM |

The trade-offs behind each decision are in [docs/project/ARCHITECTURE.md](docs/project/ARCHITECTURE.md).

## Architecture

```mermaid
flowchart LR
    Browser["React SPA<br/>(admin app + public portal)"] --> Caddy["Caddy<br/>TLS + reverse proxy"]
    Caddy --> API["ASP.NET Core API<br/>(modular monolith)"]
    API --> PG[("PostgreSQL 16")]
    API --> Files[("Encrypted file volume")]
    API --> Gotenberg["Gotenberg<br/>Word to PDF"]
    API --> Resend["Resend email API"]
    API -- "OTLP metrics (push)" --> Prom["Prometheus"]
    API -- "OTLP logs (push)" --> Loki["Loki"]
    Grafana["Grafana"] -- queries --> Prom
    Grafana -- queries --> Loki
```

- **Backend:** .NET 10, ASP.NET Core, EF Core with Npgsql, FluentValidation, Stateless; ASP.NET Core Identity + OpenIddict for auth.
- **Frontend:** React 19, TypeScript, Vite, TanStack Router/Query/Table, react-hook-form + zod, Tailwind CSS with shadcn/ui, pdf.js.
- **Infrastructure:** PostgreSQL 16, Docker Compose, Caddy, GitHub Actions, GitHub Container Registry, SonarCloud, OpenTelemetry, Prometheus, Loki, Grafana.

Details: [architecture](docs/project/ARCHITECTURE.md) · [data model and state machines](docs/project/DATA_MODEL.md)

## Testing and quality

| Suite | Scope |
|---|---|
| Backend unit (xUnit, CsCheck, ArchUnitNET) | Domain rules, state machines, validation, encryption, architecture rules |
| Backend integration (xUnit, Testcontainers) | The HTTP API against real PostgreSQL: authorisation, every transition and refusal, concurrency, encryption at rest, rate limits, log privacy |
| Frontend unit (Vitest, Testing Library) | Components, forms, hooks |
| End-to-end (Playwright) | 17 specs covering the admin and candidate flows against the full Docker stack, plus a check that telemetry reaches Prometheus, Loki and Grafana |

**Last full local run (2026-12-11):**
- Backend: 882 unit and 1,081 integration tests passed.
- The end-to-end run passed.
- The build had 0 warnings, with warnings treated as errors.

**CI** repeats all of it on every push and adds the SonarCloud quality gate.

Each feature slice has numbered acceptance criteria ([`docs/slices/`](docs/slices/)) that guided implementation and tests. From slice 4 on they were written and confirmed before implementation; for slices 1–3 they were written afterwards from the delivered behaviour. See [docs/project/TESTING.md](docs/project/TESTING.md).

## Getting started

Requirements: Docker. Developing outside containers also needs the .NET 10 SDK and Node.js 24.

```bash
cp .env.example .env      # fill in the values; each one is explained in the file
docker compose up -d --build
```

- **App:** open `https://localhost` and sign in with `ADMIN_EMAIL` / `ADMIN_PASSWORD` from `.env`. Caddy uses a local certificate authority, so the browser warns at first.
- **Database:** migrations run automatically on startup.
- **Email:** off unless you add a Resend API key. Without it, candidate links can be copied from the admin app.
- **Grafana:** listens on `http://127.0.0.1:3000`. Set `GRAFANA_PORT` in `.env` if that port is taken or reserved.

```bash
dotnet test backend/CoreSuite.slnx     # backend unit + integration tests (Docker required)
cd frontend && npm ci && npm run test  # frontend unit tests
node scripts/e2e.mjs                   # full stack + Playwright, in an isolated Compose project
```

Running the API and the Vite dev server directly, and regenerating the API client after a backend change, are covered in [docs/project/DEPLOYMENT.md](docs/project/DEPLOYMENT.md#local-development).

## How it was built

I built CoreSuite with Claude Code, following the workflow documented in [`AGENTS.md`](AGENTS.md). I was responsible for the product requirements and business rules, the domain-modelling and architecture decisions, the technical direction, and final acceptance of the implementation. The AI proposed designs; I chose, changed or rejected them.

**My part:**
- defined the requirements and business rules (the NZ compliance spec was drafted with AI help) and confirmed the acceptance criteria;
- reviewed and approved each slice's design and implementation plan, and made the business and architecture trade-offs, sometimes overriding the AI's recommendation;
- reviewed the audit findings and test results before merging, and looked at the code where needed;
- made the deployment and operational decisions.

**AI agents:**
- wrote most of the application code and tests;
- ran a separate AI-assisted code-audit pass on each feature slice. Its findings were addressed within the workflow: fixed, deferred to a later slice, or explicitly accepted by me, and recorded in the slice's retrospective.

That audit was performed by another AI agent, not through an independent human review or professional security audit. It does not guarantee correctness or security. My review focused on design decisions, audit findings, test results and critical implementation areas, rather than a line-by-line review of all AI-generated code. Automated tests and CI checks provide additional evidence of quality, but do not replace human review.

The 18 feature slices are in [`docs/slices/`](docs/slices/). Each has a short retrospective ([`docs/retrospectives/`](docs/retrospectives/); those for slices 1–7 were written afterwards from the plans and session logs) recording the decisions made, the audit findings and how each was resolved, and known technical debt.

See [docs/project/AI_ENGINEERING.md](docs/project/AI_ENGINEERING.md) for the full process, what I decided, and the limits of the approach.

## Current limitations

- **Accounts:** one administrator role. No user management, password reset or multi-factor authentication.
- **Contract signing:** only the onboarding agreement is signed in the app. Later contracts are signed elsewhere and uploaded.
- **Hosting:** a single host. Encrypted backups are made every night and before each deploy; restoring one is manual. Alerts are emailed through Resend, and a check from outside the server is built but switched off while no server runs permanently. The demo instance on an Azure VM is stopped when not in use to save cost, and deploys are started manually.
- **Security:** no HTTP security headers (HSTS, CSP) yet, and no penetration test.
- **Contract expiry:** applied when the contract is next changed, not by a scheduled job.

The full lists are in [security](docs/project/SECURITY.md#known-gaps) and [deployment](docs/project/DEPLOYMENT.md#limitations).

## Documentation

| Document | Contents |
|---|---|
| [Architecture](docs/project/ARCHITECTURE.md) | Components, module boundaries, onboarding sequence, decisions and trade-offs |
| [Data model](docs/project/DATA_MODEL.md) | Entities, relationships, constraints, state machines |
| [Security](docs/project/SECURITY.md) | Authentication, encryption, uploads, signature evidence, known gaps |
| [Testing](docs/project/TESTING.md) | Strategy, suites, commands, verified results |
| [Deployment](docs/project/DEPLOYMENT.md) | Local development, services, configuration, CI/CD, monitoring, what is manual |
| [AI-assisted development](docs/project/AI_ENGINEERING.md) | Workflow, human decisions, limits of the process |
| [Requirements](docs/prd-baseline.md) and [NZ compliance spec](docs/NZ_ONBOARDING_COMPLIANCE_SPEC.md) | Business requirements |
| [Server runbook](deploy/README.md) | Setting up and deploying to a VM |

## License

[MIT](LICENSE)
