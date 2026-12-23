# Production deployment

The VPS runs the Compose stack in `~/coresuite`. It is provisioned once with `deploy/bootstrap-vps.sh` (header of that file). Deploying is manual (since 2026-12-11, when the VM was deleted to save cost): a push to `main` runs every check but does not deploy.

## Deploying

GitHub → Actions → **Deploy** → **Run workflow** → branch `main` → **Run workflow**. CLI: `gh workflow run deploy.yml --ref main`.

The deploy builds and tests nothing. Every push to `main` runs **CI** (`.github/workflows/ci.yml`), which builds the api and web images once, runs the E2E tests against them and publishes them to GHCR tagged with the commit SHA. The deploy promotes those images:

- **sha** left blank deploys the newest commit on `main` whose CI run succeeded. If that is not the head of `main` (the head's run is still going or failed, or it changed only documentation), the run says so in a notice.
- **sha** set to an older commit is a rollback: `gh workflow run deploy.yml --ref main -f sha=<commit>`. GHCR keeps the images of the newest 20 commits.
- A commit without a successful CI run on `main`, or whose images are gone, is refused before the VPS is contacted.
- **A rollback does not revert the database.** The api applies EF Core migrations when it starts and never migrates down, so older code would run on the newer schema. Roll back only to a commit with the same migrations (`git diff --stat <commit> main -- '**/Migrations/**'` is empty), or restore the backup made before that deploy as well ("Backups" below).
- Only one deploy runs at a time, and a running deploy is never cancelled. A second one waits; a third dispatch replaces the waiting second one.
- The `production` environment lets only `main` deploy, so a run started from another branch gets no secrets.

### New VM

1. Run `deploy/bootstrap-vps.sh` there first (header of that file), with the two public keys for backups ("Backups" below).
2. Open the firewall: on Azure the VM's network security group must allow inbound TCP 80 and 443 from source **Any**. Let's Encrypt validates over port 80 from the internet, and the deploy job's last step checks `https://<DOMAIN>/api/health` from a GitHub runner; a rule limited to your own IP fails both. Port 22 must be reachable from GitHub's runners for the deploy job.
3. Build `VPS_KNOWN_HOSTS` on the VM itself, not with `ssh-keyscan` from Windows (it fails on OpenSSH's `sntrup761` key exchange):

   ```bash
   echo "<VPS_HOST> $(cut -d' ' -f1,2 /etc/ssh/ssh_host_ed25519_key.pub)"
   ```

   with `<VPS_HOST>` written exactly as in the `VPS_HOST` secret (host name or IP).
4. Update `VPS_HOST`, `VPS_KNOWN_HOSTS` (and `VPS_USER` / `VPS_SSH_KEY` if they changed) and `DOMAIN` in the `production` environment.

A new VM has an empty database, so the encryption key and database password guards accept the current secrets. If the deploy job fails with "SSH to the VPS failed (exit 255)", the connection never reached the server: check these secrets, step 3 above first (every new VM has a new host key). "VPS is not provisioned" means SSH worked but step 1 is missing.

## Test server with Terraform

For manual tests, a test server is made with Terraform from your computer and deleted afterwards, so it costs money only while it exists. It starts with an empty database: never put real data on it. `deploy/terraform/base` (made once, kept) holds the resource group and a monthly budget that emails you at 50%, 80% and 100% (10 by default, in the subscription's billing currency); both are free. `deploy/terraform/test-server` (made for each test) holds the network, firewall, public IP, VM and disk. The state stays on your computer and is gitignored, like `terraform.tfvars`.

The cheap defaults are variables: a Spot VM (`spot = false` for a regular one), `Standard_D2als_v6` (2 vCPU, 4 GB, the cheapest Spot price; `Standard_B2s` has no Spot price), a 30 GB Standard HDD, and a shutdown every evening at 22:00 New Zealand time. Shut down means deallocated: the VM costs nothing, the disk and IP still do.

### Pick a region

```powershell
node scripts/azure-prices.mjs --sizes Standard_D2als_v6,Standard_D2ls_v5,Standard_B2s --currency USD
```

It lists regions from cheapest to most expensive with the Spot and regular price per hour of each size and the disk's price per month (`—` means Azure has no such price there). Signed in with `az`, it also marks sizes your subscription may not use in a region and shows your free vCPU quota in the five cheapest. Whether Azure has Spot capacity is only known at `apply`. Put the region you pick in `location`; the host name changes with it.

### Set-up (once)

1. Install the tools and sign in: `winget install Hashicorp.Terraform Microsoft.AzureCLI`, then `az login`.
2. Make the base:

   ```powershell
   cd deploy/terraform/base
   copy terraform.tfvars.example terraform.tfvars   # fill in: subscription (az account show --query id -o tsv), your email, the first of this month
   terraform init
   terraform apply
   ```

3. In `deploy/terraform/test-server`, copy `terraform.tfvars.example` to `terraform.tfvars` and fill in the subscription, `admin_username` (the `VPS_USER` secret) and three files outside the repository, each with a **public** key only: the public half of `VPS_SSH_KEY`, the age public key (`age-keygen -y E:\coresuite-age-key.txt | Out-File -Encoding ascii $HOME\.ssh\coresuite-age.pub`; Windows PowerShell's `>` would write UTF-16, which the check refuses) and `$HOME\.ssh\coresuite-backup.pub` ("Backups" below). Write the paths with forward slashes, for example `"C:/Users/<you>/.ssh/coresuite-backup.pub"`. Then `terraform init`.

### A test

1. Make the server: `terraform apply` in `deploy/terraform/test-server`. It ends once the server has run `bootstrap-vps.sh` (a few minutes) and prints `fqdn` and `known_hosts_line`.
2. Point the `production` secrets at it. `DOMAIN` and `VPS_HOST` stay the same for the same label and region, so set them once; every new server has a new host key, so set `VPS_KNOWN_HOSTS` after every apply. The key was read through Azure's API with your sign-in, not from a first SSH connection.

   ```powershell
   gh secret set DOMAIN --env production --body "$(terraform output -raw fqdn)"
   gh secret set VPS_HOST --env production --body "$(terraform output -raw fqdn)"
   gh secret set VPS_KNOWN_HOSTS --env production --body "$(terraform output -raw known_hosts_line)"
   ```

3. Deploy: `gh workflow run deploy.yml --ref main` ("Deploying" above). Nothing needs to be done on the server.
4. Test at `https://<fqdn>`.
5. Delete it: `terraform destroy`. Then check that nothing is left: `az resource list -g coresuite-test -o table` shows nothing (the budget is not a resource and stays).

### When something is wrong

- **No Spot capacity**, or Azure took the Spot VM back (it is deallocated, not deleted): `apply` fails with Azure's message, or the server stops answering. Run `terraform apply -var spot=false` (a regular VM; `-var vm_size=Standard_B2s` is the cheapest regular one), or try again later.
- **`apply` says the server did not finish its set-up**: read the set-up log through Azure's API (the VM has no Serial console: no boot diagnostics and no password): `az vm run-command invoke -g coresuite-test -n coresuite-test --command-id RunShellScript --scripts "tail -n 200 /var/log/cloud-init-output.log"`, or `ssh` in with the deploy key. Fix the cause, then `terraform destroy` and `terraform apply`.
- **Certificates**: Let's Encrypt gives at most 5 certificates for the same host name in 7 days, and every new server asks for one. Keep a server for the whole test rather than making a new one for each step; if the limit is reached, wait or use another `domain_name_label`.

## Backups

Every night at 02:30 New Zealand time, and before every deploy, `backup.sh` saves the database, the uploaded files and the sign-in keys into one encrypted file, `~/coresuite-backup/coresuite-<UTC time>.tar.age`. The server keeps those of the last 7 days, and never fewer than 7. Your computer fetches them once a day and keeps the last 14 days plus one per month for 6 months. Up to one day of work can be lost.

Metrics, logs and TLS certificates are not in the backup; they build up again by themselves.

### The keys, and where they belong

| Key | Where it is kept | Never |
|---|---|---|
| age private key (opens the backups) | Offline, for example on a USB stick and on paper in a safe | on the server (except during a recovery), or on the disk that holds the backups |
| `DATA_ENCRYPTION_KEY` (opens personal details and files inside a backup) | GitHub secret, plus the same offline place | in or next to a backup |
| age public key (makes backups) | The server, `~/coresuite-backup/recipient.txt` | (not secret) |
| SSH key that fetches backups | Your computer | used for anything else: it can only list and fetch backups |

**A backup is useless without both the age private key and `DATA_ENCRYPTION_KEY`.** Check that you can read both before you rely on the backups.

### Set-up (once)

Do this before the next deploy: a deploy over existing data is refused until the server can make backups.

1. On your computer, in PowerShell, install age and make the two key pairs (`E:` is the USB stick):

   ```powershell
   winget install FiloSottile.age
   age-keygen -pq=false -o E:\coresuite-age-key.txt
   ssh-keygen -t ed25519 -f $HOME\.ssh\coresuite-backup
   ```

   `age-keygen` prints the public key (`age1...`, 62 characters). `-pq=false` is needed because newer versions of age make a post-quantum key by default (`age1pq1...`, about 2,000 characters), which the server script refuses: the age version a server installs may be too old for it. With an older age that does not know the option, leave it out. `age-keygen` does not overwrite a file: if you already made a post-quantum key, use another file name.

   Leave the passphrase of the SSH key empty: the daily task cannot type one, and the key can do nothing but fetch encrypted files.

2. Give the server the two **public** keys:

   ```powershell
   scp deploy/bootstrap-vps.sh $HOME\.ssh\coresuite-backup.pub root@<host>:/root/
   ssh root@<host> 'bash /root/bootstrap-vps.sh <deploy-user> <age1...> /root/coresuite-backup.pub'
   ```

3. Run the **Deploy** workflow. It copies the backup scripts to the server and, if there is data, makes the first backup. To make one at any time: `bash ~/coresuite/backup.sh` as the deploy user.
4. Tell SSH on your computer where the backups are. Add this to `$HOME\.ssh\config` (create the file if it does not exist):

   ```text
   Host coresuite-backup
     HostName <host>
     User <deploy-user>
     IdentityFile ~/.ssh/coresuite-backup
   ```

5. Fetch the first backup by hand, in the folder that will hold them (outside the repository). The script uses the OpenSSH client that comes with Windows (`C:\Windows\System32\OpenSSH\ssh.exe`). The server's host key must already be known: connect once with `ssh coresuite-backup list` and compare the fingerprint.

   ```powershell
   mkdir D:\coresuite-backups; cd D:\coresuite-backups
   node <repository>\scripts\fetch-backup.mjs
   ```

6. Let Windows do it every day, also when the computer was off at that time:

   ```powershell
   $action = New-ScheduledTaskAction -Execute (Get-Command node).Source -WorkingDirectory D:\coresuite-backups -Argument '"<repository>\scripts\fetch-backup.mjs"'
   $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -RunOnlyIfNetworkAvailable -AllowStartIfOnBatteries
   Register-ScheduledTask -TaskName 'CoreSuite backup' -Action $action -Settings $settings -Trigger (New-ScheduledTaskTrigger -Daily -At 09:00)
   ```

### When something is wrong

- **A backup failed**: the server emails `ADMIN_EMAIL`. Without email, `~/coresuite-backup/last-result` says so, and `journalctl -u coresuite-backup` shows the reason.
- **Your computer shows a message**: it could not reach the server, or the server's newest backup is older than 36 hours.
- **The server emails that nothing was fetched for 7 days**: check the task *CoreSuite backup* in the Task Scheduler.
- **A deploy stopped at the backup**: nothing was deployed. The log names the step that failed.

### Restoring

You need a machine with Docker, `age` and this repository at the version the backup names, or a newer one (the api then applies the missing migrations when it starts). On Windows, use Git Bash.

1. Put the `.env` next to `docker-compose.yml`. Its `DATA_ENCRYPTION_KEY` must be the one the backup was made with; the script checks it.
2. Get the images: `docker compose build`, or `docker compose pull` with `IMAGE_REPO` and `IMAGE_TAG` set.
3. Run:

   ```bash
   bash deploy/restore.sh <backup.tar.age> --identity <age private key file>
   ```

It checks the keys and the backup before it changes anything, loads the data, compares the number of rows in every table, looks for the file of every document, and then starts the application.

- `--replace-existing` is needed when the stack already holds data. **That data is deleted.**
- `--real-recovery` is needed when `RESEND_API_KEY` is set, because the restored application then emails real people.

**After losing the server**: set up a new VM (above), with the two public keys. Run the **Deploy** workflow: the server is empty, so it skips the backup and starts an empty application. Copy the backup and the age private key to the server, then:

```bash
bash ~/coresuite/restore.sh <backup.tar.age> --identity <age private key file> --real-recovery --replace-existing
shred -u <age private key file>
```

**After a failed migration**: note the name of the backup the failed deploy made (its log shows it). Deploy the previous commit (`-f sha=<commit>`), then restore that backup with the two commands above. Everything entered since that backup is lost.

### Rehearsal

Do this once before relying on the backups, and again after larger changes.

1. Clone the repository into a new folder, for example `coresuite-rehearsal`, so that it gets its own volumes. Use the newest `main`, which is newer than the backup: this also tries the migration of an older version. Stop your local stack if it runs: both use the same ports.
2. Write an `.env` with the production `DATA_ENCRYPTION_KEY`, `DOMAIN=localhost`, **no `RESEND_API_KEY`**, and new values for the passwords (`ADMIN_PASSWORD` is not used: the accounts come from the backup). Get the images and restore your newest backup as above. Note how long it takes.
3. On `https://localhost`, sign in with the production administrator's password, open one person's tax and bank details, download one file, and open one candidate link that is still open, with its host replaced by `localhost`.
4. Delete the copy, because it holds real personal data: remove that stack with its volumes (`docker compose down -v` in the rehearsal folder only), then delete the folder with its `.env`.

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
| `POSTGRES_APP_PASSWORD` | yes | Password of `coresuite_app`, the restricted database role the application works with (`openssl rand -hex 24`). Must differ from `POSTGRES_PASSWORD` and contain no `;`; avoid leading or trailing spaces and a leading quote, as above. The application creates the role and sets this password at every start, so it **can** be changed: change the secret and deploy. |
| `ADMIN_EMAIL`, `ADMIN_PASSWORD` | yes | Only used at first set-up, when the database has no account yet: they create the first administrator. Changing them later creates no account and gives nobody a right; admins change their password in the app. `ADMIN_EMAIL` also receives the messages about failed backups. Both stay required. |
| `DATA_ENCRYPTION_KEY` | yes | `openssl rand -base64 32`. **Never change it once data exists**: the deploy stops if it differs from the running api's key. Keep an offline backup: GitHub secrets cannot be read back. |
| `GRAFANA_ADMIN_PASSWORD` | yes | Password of Grafana's `admin` user (`openssl rand -base64 24`). Grafana applies it only when its data volume is first created; after that, change it in Grafana itself. |
| `RESEND_API_KEY` | no | Sending-only key; without it email is off. |
| `EMAIL_FROM` | with `RESEND_API_KEY` | An address on a domain verified in Resend. |
| `VPS_HOST`, `VPS_USER`, `VPS_SSH_KEY`, `VPS_KNOWN_HOSTS` | yes | SSH access of the deploy job. |

No value may contain a line break. A missing or invalid secret fails the deploy before the VPS is touched; the messages name the secret, never its value.

**Guard limits**: the encryption key and database password checks compare with the containers that exist on the server. After `docker compose down` (containers removed, volumes kept) there is nothing to compare, and the deploy accepts any value, as on a new server. Do not run `down` on production; use `docker compose stop` / `restart`.

## Restore an administrator's rights

A restart never gives an administrator's rights back (Slice 29). If an account that still exists has lost its membership of the first company, or its `Owner` role there, give both back on the server:

```bash
cd ~/coresuite
read -r EMAIL   # type the account's email and press Enter
docker compose exec -T postgres psql -U coresuite -d coresuite -v ON_ERROR_STOP=1 -v email="$EMAIL" < restore-admin.sql
```

The last lines show the account, its company and its role (`Owner`). `(0 rows)` means that no account has this email and nothing changed. The script creates no account and changes no password. It is not needed after too many wrong passwords: that lock ends by itself after 5 minutes. The person then signs in again.

## Reset the platform administrator's own two-factor sign-in

Every member signs in with a password and a code from an authenticator app (Slice 32). A member who lost both their phone and their recovery codes is reset by the platform administrator on the company's platform page (Members card, "Reset two-factor", slice 42). That page refuses the administrator's own account, so only that account is reset here, on the server. Confirm first, by a channel other than email, that the request really comes from that person: afterwards anyone with the account's password can set up a new phone.

```bash
cd ~/coresuite
read -r EMAIL   # type the account's email and press Enter
docker compose exec -T postgres psql -U coresuite -d coresuite -v ON_ERROR_STOP=1 -v email="$EMAIL" < reset-two-factor.sql
```

The last lines show the account with `two_factor_on` = `f`. `(0 rows)` means that no account has this email and nothing changed. The script deletes the authenticator key and the recovery codes, signs the account out everywhere (sign-in cookies, trusted browsers, refresh tokens) and writes a `TwoFactorReset` row to `identity.audit_logs`. The password stays. At the next sign-in the member enters the password and must set up two-factor again before reaching the application.

## One-time migration from a hand-edited `.env` (Slice 09)

Do this before merging Slice 09 to `main`:

1. GitHub → Settings → Environments → **New environment** `production`. Under *Deployment branches and tags* choose *Selected branches and tags* and add `main`. No required reviewers.
2. On the VPS, open `~/coresuite/.env` and copy each value above into a `production` environment secret, exactly as written there (without surrounding quotes, if any). Use the GitHub UI or `gh secret set <NAME> --env production`, which prompts for the value; never pass a value as a command argument.
3. Add the four `VPS_*` secrets to `production` with the same values as the repository secrets.
4. Check the names (values are never shown): `gh secret list --env production`.
5. Merge. If a value was mistyped, the deploy fails safely: a missing secret before the VPS is contacted, a different encryption key or database password before `.env` is written. Fix the secret and re-run the job.
6. After a green deploy, delete every repository-level copy of these secrets (Settings → Secrets and variables → Actions; keep `SONAR_TOKEN`, which CI's `sonar` job needs) so only `production` holds them; repository secrets are readable by any workflow run on any branch. Keep the offline backup of `DATA_ENCRYPTION_KEY`.
