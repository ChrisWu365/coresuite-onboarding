# Slice 18: Observability (metrics, logs and alerts)

## Goal
The operator sees how the running system behaves without logging on to the server: API metrics and runtime health in Prometheus, the API's logs in Loki, dashboards, log search and alerts in Grafana (PRD §8).

## Scope
- OpenTelemetry in the API: the built-in ASP.NET Core, Kestrel and .NET runtime meters, one email delivery counter, and the existing `ILogger` output, exported over OTLP.
- Prometheus (metrics, OTLP receiver), Loki (logs, OTLP endpoint) and Grafana (dashboard, log search, alert rules), provisioned from files in the repository, in the existing Compose stack.
- New security and startup log entries: failed sign-in, rate-limit rejection, invalid or expired portal link, one startup summary.
- A privacy rule for every log entry, with a test.
- A size cap on every container's Docker log.
- A deployment secret for the Grafana admin password; CI checks that metrics and logs arrive.

## Out of scope
Traces (Tempo) and an OpenTelemetry Collector; logs of the other containers (Postgres, Caddy, Gotenberg) in Loki; a Postgres exporter and Caddy metrics; Serilog; per-request log lines (Prometheus already holds request counts and durations, and raw request paths would carry portal tokens); on-call paging.

## Acceptance Criteria

Status: **CONFIRMED** (Human Gate 1a, 2026-12-11, all recommended defaults: Grafana only through an SSH tunnel; alerts shown in Grafana only; client IP in failed sign-in and rate-limit entries only; metrics kept 15 days, logs 7 days; the email counter is the only custom metric).

### Metrics
- **AC-18.1** Given the stack runs, when the API serves requests, then within one minute Prometheus holds the API's HTTP server metrics (request count and duration by method, route template and status code) and .NET runtime metrics (memory, garbage collection, thread pool), sent by the API over OTLP. Route labels are route templates (for example `api/public/candidates/{token}/summary`), never raw paths, so no portal token reaches a label.
- **AC-18.2** Every email send attempt (direct sends and outbox jobs) increments one counter labelled with the email kind and the outcome (`sent` / `failed`). No address, name or candidate id appears in any metric label.
- **AC-18.3** Prometheus keeps metrics for 15 days and Loki keeps logs for 7 days, then deletes them on their own.

### Logs
- **AC-18.4** Every API log entry the current levels allow (Information and above; `Microsoft.AspNetCore` at Warning, as today; `Microsoft.EntityFrameworkCore.Database.Command` at Warning, so the outbox poll does not write one entry per SQL command: changed by the human 2026-12-14, `fix/18-log-noise`) is sent to Loki over OTLP with its level, category, message and structured fields, and, inside a request, the request's trace id. The console output stays as it is.
- **AC-18.5** On start, the API writes one Information entry with the version (the deployed image tag, `dev` locally), the environment, whether email is on or off, and the PDF converter address. It never contains a secret value.
- **AC-18.6** A failed sign-in (wrong password or unknown account) writes one Warning entry with the client IP address, never the email address entered. A locked-out attempt also keeps the existing lockout entry (which has no IP), so it writes both; the login page's answer is unchanged.
- **AC-18.7** A request rejected by a rate limit (429) writes one Warning entry with the policy name, the route template and the client IP address.
- **AC-18.8** A portal request rejected because its link is unknown (`link_not_found`) or expired writes one Warning entry with the reason and the route template, never the token.
- **AC-18.9** Privacy: no log entry, on the console or in Loki, contains a portal token, a name, an email address, a phone number, an IRD number, a bank account number or health free text. Entries identify records by id only. A test runs the full candidate journey (invite, wizard, signing, induction, activation) and a failed sign-in with a capturing logger and finds none of the test candidate's or admin's values in any entry.
- **AC-18.10** If Prometheus or Loki is stopped or unreachable, the API keeps working: startup, requests and the email outbox succeed, the export failures cost no request time, and the export buffer stays bounded (entries are dropped, memory does not grow). Without an OTLP endpoint configured (local `dotnet run`, tests), nothing is exported and nothing about it is logged.

### Grafana
- **AC-18.11** Grafana starts ready to use, with nothing set up by hand: Prometheus and Loki data sources, a "CoreSuite API" dashboard (request rate, 5xx ratio, p95 latency by route, runtime memory, emails sent / failed) and log search, all provisioned from files in the repository. The 5xx ratio axis starts at 0 % and shows at least up to 5 %; runtime memory is one line across API restarts (`max` over the instance series) (human, 2026-12-14, `fix/18-dashboard-panels`).
- **AC-18.12** Grafana's admin password comes from a new secret `GRAFANA_ADMIN_PASSWORD`; anonymous access and sign-up are off.
- **AC-18.13** (changed by slice 50: alerts are emailed, a disk rule was added, and the p95 rule also needs 20 requests) Provisioned alert rules, shown in Grafana only (no email or other notification): the API sent no metrics for 5 minutes; the 5xx ratio is above 5 % over 10 minutes (at least 20 requests); an email failed in the last 15 minutes; p95 latency is above 2 s over 10 minutes.
- **AC-18.14** Grafana is reachable only through an SSH tunnel: its port is published on the server's loopback address (`127.0.0.1`) only, and Caddy does not route to it. Prometheus and Loki publish no port and are reachable only from the API and Grafana.

### Containers, deployment and CI
- **AC-18.15** Every service in `docker-compose.yml` uses Docker's `json-file` log driver capped at 10 MB × 3 files. Prometheus, Loki and Grafana are pinned image versions with a memory limit (256 MB for Prometheus and Loki, 512 MB for Grafana, which also installs no default app plugins: changed by the human 2026-12-14 after Grafana thrashed the disk at 256 MB, `fix/18-grafana-memory`) and `restart: unless-stopped`, on an internal observability network shared with the API. `scripts/compose.test.mjs` checks all of this.
- **AC-18.16** `GRAFANA_ADMIN_PASSWORD` joins the production secrets: `.env.example`, `docker-compose.yml`, the `REQUIRED` list in `scripts/render-env.mjs` with its validation, the deploy job's render step and `deploy/README.md`, which also explains how to open Grafana.
- **AC-18.17** The CI E2E job checks, after the Playwright run, that Prometheus holds the API's HTTP request metric and Loki holds the startup entry of AC-18.5; otherwise the job fails.
