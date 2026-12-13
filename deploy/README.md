# Production deployment

The VPS runs the Compose stack in `~/coresuite`. It is provisioned once with `deploy/bootstrap-vps.sh` (header of that file). Deploying is manual (since 2026-12-11, when the VM was deleted to save cost): a push to `main` runs every check but does not deploy.

## Deploying

GitHub → Actions → **Deploy** → **Run workflow** → branch `main` → **Run workflow**. CLI: `gh workflow run deploy.yml --ref main`.

The deploy builds and tests nothing. Every push to `main` runs **CI** (`.github/workflows/ci.yml`), which builds the api and web images once, runs the E2E tests against them and publishes them to GHCR tagged with the commit SHA. The deploy promotes those images:

- **sha** left blank deploys the newest commit on `main` whose CI run succeeded. If that is not the head of `main` (the head's run is still going or failed, or it changed only documentation), the run says so in a notice.
- **sha** set to an older commit is a rollback: `gh workflow run deploy.yml --ref main -f sha=<commit>`. GHCR keeps the images of the newest 20 commits.
- A commit without a successful CI run on `main`, or whose images are gone, is refused before the VPS is contacted.
- **A rollback does not revert the database.** The api applies EF Core migrations when it starts and never migrates down, so older code would run on the newer schema. Roll back only to a commit with the same migrations (`git diff --stat <commit> main -- '**/Migrations/**'` is empty), or restore a database backup as well.
- Only one deploy runs at a time, and a running deploy is never cancelled. A second one waits; a third dispatch replaces the waiting second one.
- The `production` environment lets only `main` deploy, so a run started from another branch gets no secrets.

### New VM

1. Run `deploy/bootstrap-vps.sh` there first (header of that file).
2. Open the firewall: on Azure the VM's network security group must allow inbound TCP 80 and 443 from source **Any**. Let's Encrypt validates over port 80 from the internet, and the deploy job's last step checks `https://<DOMAIN>/api/health` from a GitHub runner; a rule limited to your own IP fails both. Port 22 must be reachable from GitHub's runners for the deploy job.
3. Build `VPS_KNOWN_HOSTS` on the VM itself, not with `ssh-keyscan` from Windows (it fails on OpenSSH's `sntrup761` key exchange):

   ```bash
   echo "<VPS_HOST> $(cut -d' ' -f1,2 /etc/ssh/ssh_host_ed25519_key.pub)"
   ```

   with `<VPS_HOST>` written exactly as in the `VPS_HOST` secret (host name or IP).
4. Update `VPS_HOST`, `VPS_KNOWN_HOSTS` (and `VPS_USER` / `VPS_SSH_KEY` if they changed) and `DOMAIN` in the `production` environment.

A new VM has an empty database, so the encryption key and database password guards accept the current secrets. If the deploy job fails with "SSH to the VPS failed (exit 255)", the connection never reached the server: check these secrets, step 3 above first (every new VM has a new host key). "VPS is not provisioned" means SSH worked but step 1 is missing.

## Metrics, logs and alerts (Grafana)

The stack includes Prometheus (metrics, kept 15 days), Loki (the api's logs, kept 7 days) and Grafana (dashboard **CoreSuite API**, log search under *Explore → Loki*, and alert rules shown under *Alerting*; nothing is emailed). Their configuration lives in `observability/` and is copied to `~/coresuite/observability` on every deploy.

Grafana is not on the internet: it listens on the server's loopback address only, and Caddy has no route to it. Open it through an SSH tunnel:

```bash
ssh -L 3000:127.0.0.1:3000 <VPS_USER>@<VPS_HOST>
```

then browse to `http://localhost:3000` and sign in as `admin` with `GRAFANA_ADMIN_PASSWORD`. The same works for a local stack without the tunnel.

Logs never contain tokens, names, email addresses, IRD or bank numbers or health text, only ids (Slice 18, AC-18.9). Every container's Docker log is capped at 10 MB × 3 files.

## Secrets (GitHub environment `production`)

All production settings are secrets of the GitHub environment **`production`** (Settings → Environments). Its deployment branches are limited to `main`, so only the `deploy` job of a manual run on `main` can read them. On every deploy, `scripts/render-env.mjs` validates them on the runner, before any image is built, and `deploy/apply-env.sh` writes them to `~/coresuite/.env` (mode `600`, replaced in one step, values sent over SSH stdin). **Never edit `~/coresuite/.env` by hand**: the next deploy overwrites it. To change a value, change the secret and re-run the deploy.

| Secret | Required | Notes |
|---|---|---|
| `DOMAIN` | yes | Public host name served by Caddy, for example `hr.example.com`: no `https://`, port or path, never `localhost` (Caddy would then have no certificate for the real name and browsers show `ERR_SSL_PROTOCOL_ERROR`). After the stack restarts, the deploy job fails unless `https://<DOMAIN>/api/health` answers with a publicly trusted certificate. |
| `POSTGRES_PASSWORD` | yes | No `;`; avoid leading or trailing spaces and a leading quote (the api's connection string would read it differently). **Cannot be changed by a redeploy**: Postgres applies it only when the database is first created; the deploy stops if it differs from the running database's. |
| `ADMIN_EMAIL`, `ADMIN_PASSWORD` | yes | Only create the first admin account on first start. Changing them later changes no existing account; admins change their password in the app. |
| `DATA_ENCRYPTION_KEY` | yes | `openssl rand -base64 32`. **Never change it once data exists**: the deploy stops if it differs from the running api's key. Keep an offline backup: GitHub secrets cannot be read back. |
| `GRAFANA_ADMIN_PASSWORD` | yes | Password of Grafana's `admin` user (`openssl rand -base64 24`). Grafana applies it only when its data volume is first created; after that, change it in Grafana itself. |
| `RESEND_API_KEY` | no | Sending-only key; without it email is off. |
| `EMAIL_FROM` | with `RESEND_API_KEY` | An address on a domain verified in Resend. |
| `VPS_HOST`, `VPS_USER`, `VPS_SSH_KEY`, `VPS_KNOWN_HOSTS` | yes | SSH access of the deploy job. |

No value may contain a line break. A missing or invalid secret fails the deploy before the VPS is touched; the messages name the secret, never its value.

**Guard limits**: the encryption key and database password checks compare with the containers that exist on the server. After `docker compose down` (containers removed, volumes kept) there is nothing to compare, and the deploy accepts any value, as on a new server. Do not run `down` on production; use `docker compose stop` / `restart`.

## One-time migration from a hand-edited `.env` (Slice 09)

Do this before merging Slice 09 to `main`:

1. GitHub → Settings → Environments → **New environment** `production`. Under *Deployment branches and tags* choose *Selected branches and tags* and add `main`. No required reviewers.
2. On the VPS, open `~/coresuite/.env` and copy each value above into a `production` environment secret, exactly as written there (without surrounding quotes, if any). Use the GitHub UI or `gh secret set <NAME> --env production`, which prompts for the value; never pass a value as a command argument.
3. Add the four `VPS_*` secrets to `production` with the same values as the repository secrets.
4. Check the names (values are never shown): `gh secret list --env production`.
5. Merge. If a value was mistyped, the deploy fails safely: a missing secret before the VPS is contacted, a different encryption key or database password before `.env` is written. Fix the secret and re-run the job.
6. After a green deploy, delete every repository-level copy of these secrets (Settings → Secrets and variables → Actions; keep `SONAR_TOKEN`, which CI's `sonar` job needs) so only `production` holds them; repository secrets are readable by any workflow run on any branch. Keep the offline backup of `DATA_ENCRYPTION_KEY`.
