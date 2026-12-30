# Deployment and operations

The whole system runs as one Docker Compose project on one Linux host. The step-by-step server runbook is [`deploy/README.md`](../../deploy/README.md); this document explains what is deployed and what is and isn't automated.

## Local development

The quickest start is the whole stack: `cp .env.example .env`, fill it in, then `docker compose up -d --build`, and open `https://localhost`.

To work on the code outside containers:

```bash
dotnet tool restore
cd frontend && npm ci && npx playwright install chromium
```

- **API:** `dotnet run --project backend/src/CoreSuite.Api` serves `http://localhost:5080` in the Development environment.
  - It needs two PostgreSQL connection strings and `ADMIN_EMAIL` / `ADMIN_PASSWORD`. `ConnectionStrings__Owner` is the superuser that runs migrations; `ConnectionStrings__Default` names the restricted role `coresuite_app` with a password of your choice. The API creates that role itself and refuses to start if `Default` names a superuser or the owner of the tables.
  - The Compose PostgreSQL publishes no port, so run your own.
  - Development uses a committed development-only encryption key, which the API refuses in any other environment.
  - Agreement generation and previews need Gotenberg on `http://localhost:3000` (`docker run -p 3000:3000 gotenberg/gotenberg:8.30.0`). That port is also Grafana's, so stop the Compose stack first.
- **Frontend:** `cd frontend && npm run dev` serves `http://localhost:5173` and proxies `/api`, `/connect`, `/account` and `/.well-known` to the API.
- **After changing the API:** build the backend, which rewrites `backend/src/CoreSuite.Api/openapi.json`, then run `cd frontend && npm run generate-api` to regenerate the TypeScript types.

## Services

| Service | Image | Memory limit | Exposure |
|---|---|---|---|
| `web` | Caddy + built SPA | 256 MB | Ports 80/443 (the only public entry point) |
| `api` | CoreSuite.Api (.NET 10) | 1 GB | Internal; reached through Caddy |
| `postgres` | `postgres:16-alpine` | 1 GB | Internal only |
| `gotenberg` | `gotenberg/gotenberg:8.30.0` | 512 MB | Internal `converter` network only |
| `prometheus` | `prom/prometheus:v3.16.0` | 256 MB | Internal `observability` network only |
| `node_exporter` | `prom/node-exporter:v1.13.1` | 64 MB | Internal `observability` network only |
| `loki` | `grafana/loki:3.7.11` | 256 MB | Internal `observability` network only |
| `grafana` | `grafana/grafana:13.3.3` | 512 MB | `127.0.0.1:3000` only |

- **Memory:** the limits add up to about 3.8 GB, sized for a 2 vCPU / 4 GB VM. The VM has no swap, so a container held at its limit does not swap: the kernel evicts its cached program files and it re-reads them from disk, slowing every container. Size a limit above the service's measured peak.
- **Container logs:** every container's Docker log is capped at 3 × 10 MB.
- **Persistent volumes:** the database, the encrypted file storage, the signing and data-protection keys, Caddy's certificates, and the Prometheus, Loki and Grafana data.

## Configuration

All settings come from `.env`, which is documented field by field in [`.env.example`](../../.env.example):
- the domain;
- the two database passwords (owner and application role);
- the first admin account;
- the data encryption key;
- the Grafana admin password;
- the optional Resend email settings.

Compose refuses to start if a required value is missing. In production, `.env` is not edited by hand: it is rendered from GitHub Environment secrets by the deploy job.

## CI/CD

GitHub Actions runs two workflows. They follow "build once, deploy the tested artifact": the images that reach the server are the ones the E2E tests ran against.

**CI** ([`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)) runs on every push to `main` and on pull requests. Its jobs start in parallel:

1. **backend:** zero-warning build, and a check that the committed `openapi.json` is current.
2. **backend-tests:** six runners at once. One runs the unit tests, and the other five run the three integration-test collections, the largest of them on three runners, each against its own PostgreSQL container. Each uploads its coverage.
3. **frontend:** lint, type-check, build, and a check that the generated files are current.
4. **frontend-tests** and **scripts-tests:** Vitest and the deploy-script tests, with coverage.
5. **e2e:** builds the api and web images (layers cached between runs), starts the full stack, runs Playwright, then checks that telemetry arrives.
6. **sonar** (pull requests and pushes to `main`): starts when the test jobs finish. It reads their coverage reports and waits for the SonarCloud quality gate; it runs no tests itself.
7. **publish-images** (pushes to `main` only): pushes the images the e2e job tested to GitHub Container Registry, tagged with the commit SHA, and keeps the newest 20.

Actions are pinned to commit SHAs (Dependabot proposes updates weekly), the runner image and Node version are pinned, and NuGet restores in locked mode from `packages.lock.json`.

**Deploy** ([`.github/workflows/deploy.yml`](../../.github/workflows/deploy.yml)) is manual. It builds and tests nothing. It:
   - picks the newest commit on `main` whose CI run succeeded, or the commit you name (that is how a rollback works; it does not revert database migrations), and refuses one without a green CI run;
   - checks that the commit's images exist;
   - renders `.env` from secrets;
   - copies the Compose and monitoring config to the server over SSH;
   - pulls the images and runs `docker compose up`;
   - checks the public health endpoint.

Only one deploy runs at a time, and none is cancelled halfway.

Deployment was made manual in December 2026 to save cost. The demo instance runs on an Azure VM that is stopped when not in use and started, and redeployed if needed, on demand.

## Monitoring and logs

- **Export:** the API exports OpenTelemetry metrics and logs over OTLP, directly to Prometheus and Loki. There is no collector, to save memory.
- **Metrics:**
  - HTTP request rate, latency and status codes per route;
  - .NET runtime memory;
  - emails sent and failed, per email template.
- **Logs:**
  - Structured entries with the request's trace id.
  - A startup entry with the version, environment and configuration status (no secrets).
  - Warnings for failed sign-ins, rate-limit rejections and invalid or expired portal links.
- **Dashboard:** Grafana's "CoreSuite API" dashboard, provisioned from [`observability/`](../../observability/), shows request rate, 5xx ratio, p95 latency, memory, emails and logs.
- **Alert rules:**
  - 5xx ratio above 5% over 10 minutes;
  - p95 latency above 2 s over 10 minutes;
  - disk more than 80% full for 10 minutes;
  - no metrics from the API for 5 minutes;
  - any failed email in the last 15 minutes.
- **Notification:** Grafana emails alerts to the administrator's address through Resend, when a Resend key is set.
- **Check from outside:** the workflow [`outside-check.yml`](../../.github/workflows/outside-check.yml) checks the site and the age of the newest backup from GitHub. It is switched off while no server runs permanently ([how to switch it on](../../deploy/README.md#check-from-outside)).
- **Retention:** Prometheus keeps 15 days, Loki keeps 7 days.
- **Access:** Grafana is reached through an SSH tunnel (`ssh -L 3000:127.0.0.1:3000 …`).
- **Resilience:** if Prometheus or Loki is unavailable, requests are not slowed. Export runs on background threads with a bounded queue, and an integration test checks this.

## What is automated and what is manual

| Automated | Manual |
|---|---|
| Build, test, analysis and image publishing | Starting a deploy |
| Database migrations at API startup | Creating the VM and installing Docker (`deploy/bootstrap-vps.sh`, run once as root) |
| TLS certificates (Caddy) | Setting GitHub Environment secrets |
| Writing `.env` on the server from secrets | Looking at the dashboard; testing that alert emails arrive |
| Restarting crashed containers (`restart: unless-stopped`) | Restoring a backup |

## Limitations

- **Single host:** no redundancy. A VM failure is an outage until the VM is rebuilt and the data restored.
- **Backups:** made every night and before each deploy, so up to one day of work can be lost. Losing the encryption key or the backup's private key makes them unreadable ([backups](../../deploy/README.md#backups)).
- **Alerts:** one channel (email through Resend). If Grafana or Resend stops working, nothing reports it, and the health check does not cover the database.
- **Startup log entry:** if Loki is still starting when the API starts, the single startup entry can be lost. Metrics are unaffected.
- **Database migrations:** they run at startup with no separate migration step, so a long or failing migration delays or blocks the API.
- **No traces:** distributed traces are not exported; only the trace id appears in logs.
