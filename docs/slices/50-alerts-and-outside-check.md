# Slice 50: Alerts and outside check

## Goal
The operator hears about a problem before a customer reports it (PRD §17, launch checklist in §14).

## Scope
- Grafana alerts reach a person, by a channel chosen at Gate 1a: email through the Resend account the project already uses.
- A check from outside the server reports when the site is down or a backup is missing. It is built and left switched off, because no server runs permanently.
- An alert when the disk is nearly full (open item from slice 18).

## Out of scope
On-call schedules; a public status page; alerts for customers; a second alert channel; changes to the api, its contract or the database.

## Acceptance Criteria

Status: **CONFIRMED** (gate policy, 2026-12-29; autonomous mode, not the human's approval).

### Alerts reach a person
- **AC-50.1** Given `RESEND_API_KEY` and `EMAIL_FROM` are set, when an alert rule fires or ends, then Grafana emails `ADMIN_EMAIL` through Resend over an encrypted connection. This replaces "shown in Grafana only" of AC-18.13. No new secret is needed.
- **AC-50.2** Given `RESEND_API_KEY` is empty (a test server, CI, most local stacks), then Grafana starts normally, sends nothing and still shows its alerts.
- **AC-50.3** Given an alert that ends within 2 minutes (a restart, a deploy), then no email is sent. One slow request on a quiet site is no alert: the p95 rule needs 20 requests in 10 minutes, like the 5xx rule. A lasting alert is emailed once, again every 12 hours while it lasts, and once when it ends; rules that fail for the same reason share one email.
- **AC-50.4** Given Prometheus or the disk metric cannot be read, then that is itself an alert: a broken check never looks like a healthy one.

### Disk nearly full
- **AC-50.5** Given the server's disk is more than 80% full for 10 minutes, then the alert "Disk more than 80% full" fires. It comes before 90%, where Loki stops storing logs.
- **AC-50.6** The disk metric comes from one small container that is pinned, limited in memory, publishes no port, sits only on the internal `observability` network, and sees no file of the host and no stored metric.

### Check from outside
- **AC-50.7** Given the check is on, when `https://<DOMAIN>/api/health` does not answer 200 with a publicly trusted certificate in three tries one minute apart, then the run fails and says that the site is down.
- **AC-50.8** Given the check is on, when the newest complete backup on the server is 36 hours old or older, there is none, or the server cannot be asked in three tries, then the run fails and says so. A problem with the site does not hide one with the backups, and the reverse.
- **AC-50.9** The check is off until the repository variable `OUTSIDE_CHECK` is `on`; a run started by hand always checks, so the set-up can be tried first. When on, it runs about every 30 minutes (GitHub may delay or drop a run). A missing setting fails the run and is named.
- **AC-50.10** The check's SSH key can only list backups: whatever it asks for, it gets the list. It cannot download a backup, mark one as fetched, or open a shell, whatever version of the scripts is on the server. The key that fetches backups still works as before.
- **AC-50.11** The run log is public: it never shows the host name, an address, a user name, a key, or the list of backups.

### Proof and instructions
- **AC-50.12** CI proves on the real stack that Grafana loaded the five rules, the email contact and the notification policy, that the disk metric arrives, and that the outside check passes against a healthy stack with a fresh backup. CI has no Resend key, so delivery is proven by the operator's test message (AC-50.13).
- **AC-50.13** `deploy/README.md` says how alerts arrive, that a test message is sent after the first deploy and after each change of the key or sender, how to switch the outside check on and off, and what neither of them sees.

### Gaps
- **GAP-50.1** `/api/health` answers 200 while the database is down, so the outside check does not see that. Scheduled → slice 53 (the next one with backend work): a database check behind `/api/health`, no contract change. This slice was kept out of the backend because slice 52 ran in parallel.
- **GAP-50.2** If Grafana, the Resend key or Resend itself stops working, nothing reports it. Scheduled → slice 57 (sign-up, before the first customers): a watchdog that the outside check reads.

## Design (Gate 1b)
No database, API or screen change, so no ERD, contract or prototype.
- **Grafana**: `observability/grafana/provisioning/alerting/notifications.yml` holds the contact point (`$ADMIN_EMAIL`) and the policy (group by folder and alert name; wait 2 min, interval 5 min, repeat 12 h). Compose gives Grafana `GF_SMTP_*`: `smtp.resend.com:465` (TLS from the first byte), user `resend`, password `RESEND_API_KEY`; `GF_SMTP_ENABLED` is `true` only when the key is set.
- **Disk**: service `node_exporter`, all collectors off but `filesystem`, with an empty volume of its own mounted read-only at `/disk`. The file system behind a Docker volume is the disk that Postgres, the uploads and Loki share. Prometheus scrapes it every minute; rule `coresuite-disk-full`.
- **Outside check**: `.github/workflows/outside-check.yml` runs `scripts/outside-check.mjs` in the GitHub environment `monitoring` (only `main`; `deployment: false`, so no deployment records). A failed scheduled run is emailed by GitHub, which does not depend on the server or on Resend.
- **Backup list key**: `bootstrap-vps.sh` takes an optional fourth argument, installed with the forced command `SSH_ORIGINAL_COMMAND=list bash backup-serve.sh`. The limit is in the key line, so a rollback to an older script cannot widen it.

## Gate decisions
Gates 1a and 1b, drafted and reviewed 2026-12-29 (autonomous mode, `docs/rules/06-gate-decisions.md` §0). The `gate-reviewer` agreed with 2, 5, 8 and 10, marked 1, 3, 6 and 9 as topics for the human, and disagreed with 4 and 7. The agent decided all of them; the human has approved none. Decisions 11 to 13 come from the review. The changed decisions got no second review: the `code-auditor` checked them in the code.

| No. | Decision | Options | Established practice | Choice | Kind |
|---|---|---|---|---|---|
| 1 | Alert channel | (a) email through Resend SMTP; (b) Slack, Telegram, ntfy; (c) PagerDuty or similar | Alerts go where the operator already looks | (a): no new account and no new secret; the backup messages already use it | root-cause fix |
| 2 | Recipient | (a) `ADMIN_EMAIL`; (b) a new `ALERT_EMAIL` | One operator address | (a), as the backup messages do; a new optional value could be forgotten, and alerts would then be silently off | root-cause fix |
| 3 | Resend itself is down | (a) record as GAP-50.2 with a slice; (b) a second channel; (c) a watchdog now | Watchdog (dead man's switch) | (a), changed after the review: the outside check does not see this case. (c) needs a new way to read Grafana from outside | workaround until slice 57 |
| 4 | Disk metric | (a) node_exporter with an empty volume; (b) node_exporter with `/` mounted; (c) a metric from the api | node_exporter is Prometheus' own exporter | (a): least privilege (the first draft mounted the metrics volume, which it could have read), and `/` cannot be mounted this way on Windows and macOS. It sees one disk, which is all the server has | root-cause fix |
| 5 | Threshold | 80%, 85%, 90% | Warn with time left to act | 80% for 10 minutes; Loki drops logs at 90% | root-cause fix |
| 6 | Where the outside check runs | (a) scheduled GitHub Actions; (b) an uptime service; (c) the operator's computer | A probe outside the monitored host | (a): free for this public repository and no new account; GitHub switches it off after 60 days without repository activity, which the README says; (c) already warns through `fetch-backup.mjs`, but only when the computer is on | root-cause fix |
| 7 | How it is reported | (a) a failed run, which GitHub emails; (b) an issue | Fail the job; GitHub notifies | (a): no write permission and no extra code. The failed run is public, without names or addresses; that is accepted. A long outage sends one email per run | root-cause fix |
| 8 | The switch | (a) repository variable `OUTSIDE_CHECK`; (b) `gh workflow disable` | Feature switch in configuration | (a): off by default without an action by anybody | root-cause fix |
| 9 | Access to the backup list | (a) a third key that can only list; (b) reuse the fetch key | Least privilege | (a): the fetch key in GitHub could download every (encrypted) backup | root-cause fix |
| 10 | Where its secrets live | (a) a GitHub environment `monitoring`; (b) repository secrets; (c) `production` | Secrets scoped to the job that needs them | (a): repository secrets reach the deploy job through `inherit`, and `production` would give the check every production secret | root-cause fix |
| 11 | False alarms of the p95 rule | (a) at least 20 requests; (b) leave it | Minimum traffic for ratio and percentile alerts | (a): one slow PDF on a quiet site would send two emails. Changes AC-18.13 | root-cause fix |
| 12 | Grafana holds the Resend key | (a) the api's key; (b) a second key | One key per consumer | (a): it can only send, and Grafana is reachable through SSH only; a second secret for the human to create is not worth it yet | easy to change |
| 13 | Which server sent it | (a) `DOMAIN` in the sender's name; (b) nothing | Name the environment in an alert | (a) | root-cause fix |

Postponed (agreed for this run): the comparison with other products and the retrospective.
