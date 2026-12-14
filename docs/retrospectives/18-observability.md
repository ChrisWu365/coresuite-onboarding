# Slice 18 retrospective: Observability

- **Slice doc**: `docs/slices/18-observability.md` (ACs AC-18.1–18.17)
- **Branch(es)**: `feat/18-observability`
- **Delivered**: 2026-12-11 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Log store**: chose Loki over ELK/OpenSearch, because it fits next to Prometheus and Grafana within the 4 GB VM's memory, while an Elasticsearch node alone wants about 1–2 GB. (recommended)
- **No Serilog**: chose the OpenTelemetry logging provider on top of `Microsoft.Extensions.Logging` (already used everywhere through `[LoggerMessage]`) over Serilog. A second logging pipeline would add packages and duplicate what OTLP already exports to Loki. (recommended)
- **One slice**: delivered metrics, logs, dashboard and alerts as one slice instead of two, because they share the exporter setup, the compose services and the deploy changes. (recommended)
- **No Collector**: the api exports OTLP straight to Prometheus 3's OTLP receiver and to Loki's `/otlp/v1/logs`. An OpenTelemetry Collector container would add memory and a config file for no gain on a single node. (recommended)
- **Gate 1a defaults (all five accepted)**: 15 d metrics and 7 d log retention; Grafana reachable only through an SSH tunnel on `127.0.0.1:3000` (no public route through Caddy); new required secret `GRAFANA_ADMIN_PASSWORD`; four alert rules (5xx burst, api silent, failed email, memory), shown in Grafana only, with no notification channel; failed sign-ins, 429s and portal link rejections logged with ids and IPs only. (recommended)
- **Email port**: `IEmailSender.SendAsync` takes an email kind (the template key) and `BatchEmail` carries one, so a `MeteredEmailSender` decorator can count sent and failed messages per kind without knowing the callers. Approved at Gate 1b. (recommended)
- **Lockout logging (audit nit 9)**: a locked-out attempt writes the existing lockout entry, which has no IP, plus the new failed-sign-in entry, which has the IP. The failed-sign-in message no longer claims "wrong password or unknown account". AC-18.6 was reworded at Gate 2 to say a locked-out attempt writes both entries. (recommended)

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| should-fix | `observability/grafana/provisioning/alerting/rules.yml`, `MeteredEmailSender.cs` | The first failure of an email kind creates a counter series that starts at 1, so `increase()` returns 0 and the alert never fires | fixed: the alert counts a series that is new in the window at its full value, `Count` adds 0 to the other outcome, and a test proves both series exist after the first send |
| should-fix | `LogPortalRejectionsAttribute.cs:37` | The 404 detection compared the message string (rule 01 §4) | fixed: `ToProblem` puts `error.Code` in `reason` for 404 as it already did for 403; the filter matches on the codes |
| should-fix | `ObservabilityPrivacyTests.cs` | Capture started after the admin sign-in, and no error path was covered | fixed: capture starts first, and the journey forces a 500 whose exception text is also checked |
| should-fix | `ObservabilitySetupTests.cs` | AC-18.1/18.4 were proven only by "a POST arrived" | fixed: the metric names, log message and category must appear in the bodies, `RequestPath` must not, and a test checks the trace id inside and outside a request |
| should-fix | `ObservabilityExportTests.cs` | AC-18.10 did not cover the email outbox | fixed: the outbox sends a job in under 10 s while the exporters are dead |
| should-fix | `.github/workflows/ci-cd.yml` (e2e) | The startup entry could be sent before Loki was ready, so the check could flake | fixed: the api is restarted and its health awaited before the check, in CI and in `scripts/e2e.mjs` |
| should-fix | `.github/workflows/ci-cd.yml` (deploy) | `rm` + `scp` left the running Prometheus, Loki and Grafana containers on the old config files | fixed: the deploy force-recreates the three containers |
| should-fix | `docs/rules/01-backend-dotnet.md` §4 | The email port description was stale, and there was no log privacy rule | fixed |
| nit | `Login.cshtml.cs:50-53` | A locked-out attempt writes two entries, and the message was inaccurate | fixed: message reworded; both entries kept (see §1) |
| nit | `ResendEmailSenderTests.cs` AC_07_6 | `Assert.NotNull` on the resolved sender was trivially true | fixed: the test sends through the port and sees the Resend call (equivalent assertion, not weakened) |
| nit | `ObservabilitySetup.cs:75-79` | Scopes (which carry `RequestPath` with portal tokens) were off only by default | fixed: `IncludeScopes = false` set explicitly with a why-comment, and a test proves `RequestPath` is absent |
| nit | `MeteredEmailSender.cs:26-30` | A cancelled send counted as failed | fixed: cancellation is rethrown uncounted |
| nit | `StartupSummary.cs:13-14` | The converter URL was logged raw and could carry user info | fixed: only scheme, host, port and path are logged |
| nit | `HsPortalController.cs:2` | The HS portal imports the candidate portal namespace for the attribute | not a defect: it already depends on `PortalErrors` from the same namespace |
| nit | `check-observability.mjs` | Grafana provisioning was checked only statically | fixed: the check confirms 4 alert rules and the dashboard through Grafana's API |
| nit | compose, `.env.example`, `deploy/README.md` | `OTEL_EXPORTER_OTLP_PROTOCOL` was unused; nothing tested that the docs name every secret | fixed: variable removed; `render-env.test.mjs` checks `.env.example`, the README and the deploy step |

## 3. Drift & Tech Debt Watch

- **Log volume**: EF `Database.Command` entries at Information go to Loki (levels unchanged, AC-18.4). Revisit if Loki gets near its 256 MB memory limit, or if its disk use grows faster than 7 days of retention can absorb. *Follow-up 2026-12-14: resolved, `Database.Command` at Warning (`fix/18-log-noise`).*
- **Unbounded security entries**: under a 429 or failed-sign-in flood, the entries are bounded only by the 2048-entry export queue and the Docker log cap. Revisit if an attack fills Loki.
- **Startup entry after a full-stack restart**: if Loki is not ready yet, the api's single startup entry can be lost in production. CI avoids this by restarting the api. Revisit if the startup entry is ever used for alerting.
- **Alerts are shown in Grafana only**: there is no notification channel yet. Revisit when someone has to be paged.
- **Memory budget**: the container limits now add up to 3.5 GB of the 4 GB VM. Any new container needs a memory review first.
- **Every 404 now carries `reason`**: this is a body change for all controllers, including admin ones; the OpenAPI contract is unchanged. Clients that compare 404 bodies exactly would notice.

## 4. Time & Token Usage

- **Agent time**: see the `session-usage.mjs` output below. The session also covered CV, public-repo and .NET 10.0.16 work before the slice started.

```text
Session 4ec820f9-cdef-445b-8296-4baee1a485d5  2026-12-11 02:16Z → 2026-12-11 06:43Z (wall 4 h 27 min)
  First prompt: <ide_opened_file>The user opened the file d:\1_Projects\github\human-resource-management\AGENTS.md i
  Branches: main, fix/09-public-repo-hygiene, fix/17-dotnet-10-0-16, docs/git-committer-rule, feat/18-observability
  Models: claude-opus-5-5
  Active 42 min 4 s | 199 requests | 171 tool calls | output 170,968 | fresh input 380,464 | cache read 39,670,449
  Wall split: active 42 min 4 s | waiting on the human 3 h 8 min | waiting on background work 36 min 39 s
  Time per tool: Bash 148× 15 min 51 s | Write 5× 0 min 18 s | Edit 4× 0 min 5 s | SendMessage 3× 0 min 5 s | Agent 6× 0 min 1 s | Read 3× 0 min 0 s | Skill 1× 0 min 0 s
       6 min 8 s  Bash: Run browser E2E and observability check against the real stack
      3 min 42 s  Bash: Delete old run logs and dockerbuild artifacts
      0 min 30 s  Bash: Pin Bcl.Cryptography, restore and check for vulnerable packages
      0 min 29 s  Bash: Run zero-warning build and check contract hash
      0 min 25 s  Bash: Narrow keyword matches and inspect interaction log
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | Sonnet | implementation | 9:17 | 168,639 | 46 |
| `code-auditor` | Opus | audit | 5:07 | 145,023 | 26 |
| `backend-dev` | Sonnet | audit fixes | 3:42 | 193,896 | 13 |
| `frontend-dev` | — | not used (no frontend change) | — | — | — |

## 5. Diff Footprint

```text
Range: main...feat/18-observability

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 10 | +889 / −14 |
| docs | 6 | +155 / −3 |
| production | 38 | +1119 / −25 |

Hand-written production files: 38 (+1119 / −25)
```
