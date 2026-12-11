# Architecture

CoreSuite is one ASP.NET Core application, a React single-page app and a few supporting containers, all run by Docker Compose on one host. This document covers the components, the module boundaries, the main workflow and the decisions behind them. The entities and state machines are in [DATA_MODEL.md](DATA_MODEL.md).

## Components

```mermaid
flowchart LR
    subgraph Browser
        SPA["Admin app<br/>(React SPA)"]
        Portal["Candidate / H&S portal<br/>(same SPA, public routes)"]
    end

    subgraph "Docker Compose (single host)"
        Caddy["Caddy<br/>TLS, static files,<br/>reverse proxy"]
        API["CoreSuite.Api<br/>ASP.NET Core"]
        PG[("PostgreSQL 16")]
        Files[("Encrypted file<br/>storage volume")]
        Gotenberg["Gotenberg<br/>Word to PDF"]
        Prom["Prometheus"]
        Loki["Loki"]
        Grafana["Grafana<br/>(localhost only)"]
    end

    Resend["Resend<br/>email API"]

    SPA -- "OIDC + bearer token" --> Caddy
    Portal -- "link token" --> Caddy
    Caddy -- "/api, /connect, /account" --> API
    API --> PG
    API --> Files
    API -- "internal network" --> Gotenberg
    API -- "HTTPS" --> Resend
    API -- "OTLP metrics" --> Prom
    API -- "OTLP logs" --> Loki
    Grafana --> Prom
    Grafana --> Loki
```

| Component | Responsibility |
|---|---|
| Caddy (`web` container) | TLS certificates; serves the built SPA; proxies `/api`, `/connect`, `/account` and `/.well-known` to the API. One origin, so no CORS. |
| `CoreSuite.Api` | Host process: the OpenIddict authorization server and sign-in page, encryption and data-protection keys, rate limiting, OpenTelemetry, module wiring, migrations at startup |
| `Modules.Identity` | ASP.NET Core Identity users and roles, OpenIddict stores, admin and client seeding |
| `Modules.Hr` | The domain: candidates, employees, sites, documents, contracts and templates, H&S, email templates, the email outbox and its worker, the audit log |
| `SharedKernel` | Building blocks shared by modules: field encryption, file storage, the email port, the audit interceptor, the PDF converter client, base controllers, rate-limit policies |
| Gotenberg | Converts Word to PDF (LibreOffice). Reachable only on an internal network; webhooks and Chromium routes are disabled. |
| Prometheus, Loki, Grafana | Metrics, logs, dashboard and alert rules ([DEPLOYMENT.md](DEPLOYMENT.md#monitoring-and-logs)) |

## Code organisation

The backend is a modular monolith built from vertical slices. A use case lives in one folder, for example `Modules/CoreSuite.Modules.Hr/Features/Candidates/Activate/`, which holds its request, validator and handler. The area's controller maps HTTP to it. Domain entities, their state machines and their EF configuration live beside the features (`Candidates/`, `Contracts/`, `HsDocuments/` and so on).

ArchUnitNET tests (`backend/tests/CoreSuite.UnitTests/ArchitectureTests.cs`) enforce these rules on every build:

- Controllers do not depend on a `DbContext`.
- A module depends on another module only through a public `Queries` interface.
- `SharedKernel` does not depend on modules or the API host.
- A slice's handler is used only by its own slice and its area's controller.
- Domain code does not depend on ASP.NET Core.

The frontend mirrors this. Feature folders sit under `frontend/src/features/`, routes are files under `frontend/src/routes/`, and `eslint-plugin-boundaries` rejects imports that cross features. API types are generated from the backend's OpenAPI document and never written by hand. Further rules are in [`docs/rules/`](../rules/).

## Main workflow: onboarding

```mermaid
sequenceDiagram
    actor HR
    actor Candidate
    participant API
    participant Gotenberg
    participant Resend

    HR->>API: Create candidate (template version + H&S versions locked)
    API->>Resend: Invitation with 7-day link
    Candidate->>API: Wizard steps, uploads, submit
    alt needs review
        HR->>API: Approve / request changes / reject
    end
    API->>Gotenberg: Merged agreement .docx
    Gotenberg-->>API: PDF
    Candidate->>API: Sign agreement (drawn or typed, with consent)
    API-->>Candidate: Sealed PDF with certificate page
    Candidate->>API: Read H&S documents, pass quizzes, sign induction
    HR->>API: Activate worker
    API->>API: One transaction: employee, documents, contracts, H&S acknowledgements
```

Each arrow that changes data runs in one database transaction under a row lock on the candidate, so a double click, two browser tabs or a candidate and an admin acting at the same moment cannot leave the onboarding half-done.

## Key decisions and trade-offs

| Decision | Problem it addresses | Trade-off |
|---|---|---|
| **Modular monolith, not microservices** | A small team and a single 4 GB VM. The domain's operations span candidates, contracts, documents and H&S in one transaction. | Modules can't be deployed or scaled separately. Boundaries are kept by architecture tests instead of network calls, so a split later would be possible but isn't free. |
| **Candidate and Employee are separate records** | A candidate is a submission under review; an employee is a hired person with a lifecycle. Mixing them puts half-filled, unverified data into the employee list. | Activation copies profile and payroll fields once, so the data exists twice and the employee's payroll fields are read-only afterwards. |
| **Explicit state machines (Stateless)** | Onboarding has ten states and several actors. Ad-hoc status checks spread across handlers drift apart. | Every new action needs a trigger and a transition, which is more ceremony than setting a field. |
| **Contract status and onboarding status move together** | The agreement's status and the candidate's status must never disagree. | The onboarding status changes only as a side effect of contract events in the same transaction, which couples the two handlers. |
| **Row locks, advisory locks, partial unique indexes** | Double activation, two candidates with the same email, two pending emails for one person | PostgreSQL-specific SQL. Lock tests need a real database (Testcontainers), which makes the suite slower. |
| **Transactional outbox for background email** | A background email must not be lost when the state change commits, and must survive a temporary Resend outage. The job is saved in the same transaction and retried with back-off. After five failures it is marked failed for an admin to retry, so delivery is not guaranteed. | Only two email types use it. Emails that answer a user action directly (invitation, contract, link resend) are sent inline and are not retried: a failure is reported to the user, who can copy the link instead, or, for a link resend, the action is rolled back. |
| **Append-only versions for contract templates and H&S documents** | Evidence must show which wording a person signed or acknowledged | Old versions are never deleted. Storage grows, which is acceptable at this scale. |
| **Interfaces around I/O** (file storage, email, PDF conversion) | Swap local disk for object storage, or Resend for another provider, without touching the domain | One more abstraction per integration. |
| **One host, no Redis, no broker** | Running cost and operational simplicity for a small business | No high availability. A host failure takes the service down until it is restored ([DEPLOYMENT.md](DEPLOYMENT.md#limitations)). |

The reasoning behind each decision, including options I rejected, is recorded per slice in [`docs/retrospectives/`](../retrospectives/).
