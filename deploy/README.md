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

A new VM has an empty database, so the encryption key and database password guards accept the current secrets. If the check from outside is on, switch it off first; it needs the new `VPS_HOST` and `VPS_KNOWN_HOSTS` in the `monitoring` environment too, and its list key on the new VM ("Check from outside" below). If the deploy job fails with "SSH to the VPS failed (exit 255)", the connection never reached the server: check these secrets, step 3 above first (every new VM has a new host key). "VPS is not provisioned" means SSH worked but step 1 is missing.

## Test server with Terraform

For manual tests, a test server is made with Terraform and deleted afterwards, so it costs money only while it exists. It starts with an empty database: never put real data on it. `deploy/terraform/base` (made once, kept) holds the resource group `coresuite-test` and a monthly budget that emails you at 50%, 80% and 100% (10 by default, in the subscription's billing currency), and, in a second group `coresuite-ci`, the storage account that keeps the Terraform state and the identity GitHub signs in as. `deploy/terraform/test-server` (made for each test) holds the network, firewall, public IP, VM and disk.

The workflow `test-server.yml` makes the server, deploys the newest tested commit of `main` to it, and deletes it. It runs in the GitHub environment `test`, which only `main` may use; Azure trusts only that environment (OIDC: no Azure password or key is stored in GitHub), and the environment holds none of the production secrets. The identity may change the group `coresuite-test` and the state blobs, nothing else: it cannot delete the group, set budgets or give anyone a role. The state is in the storage account, so your computer and GitHub use the same one.

The cheap defaults are variables: a Spot VM (`spot = false` for a regular one), `Standard_D2als_v6` (2 vCPU, 4 GB, the cheapest Spot price; `Standard_B2s` has no Spot price), a 30 GB Standard HDD, and a shutdown every evening at 22:00 New Zealand time. Shut down means deallocated: the VM costs nothing, the disk and IP still do. The server itself is deleted every night at 23:00 New Zealand time.

### Pick a region

```powershell
node scripts/azure-prices.mjs --sizes Standard_D2als_v6,Standard_D2ls_v5,Standard_B2s --currency USD
```

It lists regions from cheapest to most expensive with the Spot and regular price per hour of each size and the disk's price per month (`—` means Azure has no such price there). Signed in with `az`, it also marks sizes your subscription may not use in a region and shows your free vCPU quota in the five cheapest. Whether Azure has Spot capacity is only known at `apply`. Put the region you pick in `location`; the host name changes with it.

### Set-up (once)

1. Install the tools and sign in: `winget install Hashicorp.Terraform Microsoft.AzureCLI`, then `az login`.
2. The subscription must have these providers registered, because the CI identity may not register them: `az provider register --namespace Microsoft.Compute` (and likewise `Microsoft.Network`, `Microsoft.Storage`, `Microsoft.ManagedIdentity`, `Microsoft.DevTestLab`; `az provider list --query "[?registrationState=='Registered'].namespace" -o tsv` shows what is done).
3. Make the base (again, if you made it before: it now adds the state storage and the identity):

   ```powershell
   cd deploy/terraform/base
   copy terraform.tfvars.example terraform.tfvars   # fill in: subscription (az account show --query id -o tsv), your email, the first of this month
   terraform init
   terraform apply
   terraform output
   ```

   The state of `base` stays on your computer (gitignored, like `terraform.tfvars`): it creates the storage the other state lives in.
4. Make the GitHub environment `test` and allow only `main` to use it (Settings, Environments, New environment `test`, Deployment branches and tags: Selected branches and tags, add `main`).
5. Fill the environment. Variables are not secret (ids and **public** keys); `<...>` comes from `terraform output` in `base` or from your files. Write the paths of the key files as your computer has them. Run in PowerShell:

   ```powershell
   gh variable set AZURE_CLIENT_ID --env test --body "<client_id>"
   gh variable set AZURE_TENANT_ID --env test --body "<tenant_id>"
   gh variable set AZURE_SUBSCRIPTION_ID --env test --body "<subscription id>"
   gh variable set VPS_USER --env test --body "<deploy user name, e.g. deploy>"
   gh variable set VPS_DEPLOY_PUBLIC_KEY --env test --body "$(Get-Content $HOME\.ssh\<deploy key>.pub -Raw)"
   gh variable set BACKUP_RECIPIENT --env test --body "$(Get-Content $HOME\.ssh\coresuite-age.pub -Raw)"
   gh variable set BACKUP_FETCH_PUBLIC_KEY --env test --body "$(Get-Content $HOME\.ssh\coresuite-backup.pub -Raw)"
   ```

   The secrets are the ones a deploy needs (the list at the top of this file); use **different** passwords and keys from production, because a test server is only for tests:

   ```powershell
   gh secret set VPS_SSH_KEY --env test < $HOME\.ssh\<deploy key>
   gh secret set POSTGRES_PASSWORD --env test --body (openssl rand -hex 24)
   gh secret set POSTGRES_APP_PASSWORD --env test --body (openssl rand -hex 24)   # a second, different value
   gh secret set ADMIN_EMAIL --env test
   gh secret set ADMIN_PASSWORD --env test
   gh secret set DATA_ENCRYPTION_KEY --env test --body (openssl rand -base64 32)   # exactly this form: base64 of 32 bytes
   gh secret set GRAFANA_ADMIN_PASSWORD --env test --body (openssl rand -base64 24)
   ```

   (`gh secret set` without `--body` asks for the value; with `--body (openssl rand ...)` it takes the generated value without showing it. `openssl` comes with Git for Windows but is not on PowerShell's PATH by default: if `openssl version` fails, add `C:\Program Files\Git\usr\bin` to PATH for the session. `up` checks these formats before Azure is touched.) Without `RESEND_API_KEY` a test server sends no email; to switch it on, see "Email on a test server" below. Never set that key at repository level (see the Secrets section): the deploy job also sees repository secrets.
6. The Infracost key: get a free one with `infracost auth login` (or from the Infracost dashboard), then `gh secret set INFRACOST_API_KEY` (a **repository** secret, not a `test` one: a pull request cannot reach `test`).
7. Move the state of `test-server` from your computer to the storage account. In `deploy/terraform/test-server`, copy `terraform.tfvars.example` to `terraform.tfvars` (if you have none), fill in the subscription, `admin_username` (the `VPS_USER` variable) and the three public key files (the keys from step 5; outside the repository, written with forward slashes), then:

   ```powershell
   terraform init -migrate-state
   ```

   Answer `yes` to copy the existing state. Afterwards `terraform state list` shows the same resources, and the local `terraform.tfstate` can be deleted.
8. Remove the test-server values from `production`, which now belong to `test`: `gh secret delete DOMAIN --env production`, `gh secret delete VPS_HOST --env production` and `gh secret delete VPS_KNOWN_HOSTS --env production`. Production gets its own values when a production server exists.

### Daily use

```powershell
gh workflow run test-server.yml -f action=up      # make the server and deploy; the run summary shows https://<fqdn>
gh workflow run test-server.yml -f action=down    # delete it; the summary lists what was removed
gh workflow run test-server.yml -f action=up -f spot=false   # a regular VM, when Spot has no capacity
```

`up` takes a few minutes (Terraform, then the deploy). Run `up` again on a running server to deploy again: Terraform changes nothing. Test at `https://<fqdn>`. Every night at 23:00 New Zealand time the workflow deletes the server if there is one. Only one run goes at a time; a second waits. GitHub keeps one waiting run only, so a run in progress plus a manual start can replace the waiting nightly delete: after a late test, run `down` by hand. Check afterwards that nothing is left: `az resource list -g coresuite-test -o table` shows nothing (the budget is not a resource and stays).

You can still run `terraform apply` or `terraform destroy` in `deploy/terraform/test-server` from your computer: it uses the same state, and the lock stops it when a workflow run is changing it.

### Email on a test server

Off unless you set two secrets in the `test` environment. Once they are set, **the test server sends real emails to real addresses**, so give test people only addresses that are yours. Many providers deliver `you+anna@example.com` and `you+ben@example.com` to the inbox of `you@example.com`.

1. In Resend, make a separate API key with *Sending access* only. Do not use the production key: this one can then be deleted at any time.
2. Set both secrets; each command asks for the value:

   ```powershell
   gh secret set RESEND_API_KEY --env test
   gh secret set EMAIL_FROM --env test     # a plain address on a domain verified in Resend, without a name: the api does not start with "Name <address>"
   ```

3. Run `up`, also when the server is already running. An email that failed shortly before may be tried again and now really go out: if you used addresses that are not yours, run `down` first and start empty.

The free plan's 100 emails a day count for the whole Resend account, so test emails and production emails share them. Grafana's alerts are emailed to `ADMIN_EMAIL` too. To switch email off again: `gh secret delete RESEND_API_KEY --env test`, then `up`.

### Cost of a change

A change under `deploy/terraform/` shows its effect on the monthly cost in the run summary of the Infracost workflow, and on a pull request as one comment that later commits update. The VM is priced at the regular rate, an upper bound: the Spot VM is cheaper.

### When something is wrong

- **The run fails at once naming a variable or secret**: it is missing or empty in the `test` environment (step 5). The name is shown, never the value.
- **`Terraform init` fails with `AADSTS700213: No matching federated identity record`**: the subject GitHub sends differs from the one `base` trusts. Compare the subject in the error with `gh api repos/OWNER/REPO/actions/oidc/customization/sub --jq .sub_claim_prefix`; if the repository was renamed, moved or re-created, set `github_subject_prefix` in `base/terraform.tfvars` to that value and apply `base` again.
- **A run from another branch stops before any step**: that is on purpose; only `main` may use `test`.
- **No Spot capacity**, or Azure took the Spot VM back (it is deallocated, not deleted): `up` fails with Azure's message and the summary says so; run it again with `-f spot=false` (`-var vm_size=Standard_B2s` from your computer is the cheapest regular one), or try again later.
- **`up` says the server did not finish its set-up**: read the set-up log through Azure's API (the VM has no Serial console: no boot diagnostics and no password): `az vm run-command invoke -g coresuite-test -n coresuite-test --command-id RunShellScript --scripts "tail -n 200 /var/log/cloud-init-output.log"`, or `ssh` in with the deploy key. Fix the cause, run `down`, then `up`.
- **`terraform destroy` from your computer fails with `409 OperationNotAllowed: Cannot modify extensions in the VM when the VM is not running`**: the VM is stopped (the evening shutdown or a Spot eviction), and Azure deletes the `read-host-key` run command only together with the VM. Run `down` instead, which handles this; or first run `terraform state rm azurerm_virtual_machine_run_command.host_key`, then `terraform destroy`. If the destroy fails after the run command left the state (either way), run `down` again before `up`: the run command still exists in Azure while the VM does.
- **A run was cancelled or the runner died**: the state may be locked. Run `terraform force-unlock <id>` (the id is in the error) from `deploy/terraform/test-server`, then `down` and `up`.
- **Certificates**: Let's Encrypt gives at most 5 certificates for the same host name in 7 days, and every new server asks for one. The nightly delete makes a new server every day you test: keep one server for the whole test, or use another `domain_name_label`.

## Backups

Every night at 02:30 New Zealand time, and before every deploy, `backup.sh` saves the database, the uploaded files, the sign-in keys and the list of deleted companies into one encrypted file, `~/coresuite-backup/coresuite-<UTC time>.tar.age`. The server keeps those of the last 7 days, and never fewer than 7. Your computer fetches them once a day and keeps the last 14 days plus one per month for 6 months. Up to one day of work can be lost.

Metrics, logs and TLS certificates are not in the backup; they build up again by themselves.

### The keys, and where they belong

| Key | Where it is kept | Never |
|---|---|---|
| age private key (opens the backups) | Offline, for example on a USB stick and on paper in a safe | on the server (except during a recovery), or on the disk that holds the backups |
| `DATA_ENCRYPTION_KEY` (opens personal details and files inside a backup) | GitHub secret, plus the same offline place | in or next to a backup |
| age public key (makes backups) | The server, `~/coresuite-backup/recipient.txt` | (not secret) |
| SSH key that lists backups, only for the check from outside | GitHub secret `BACKUP_LIST_SSH_KEY` | used for anything else: it can only list them |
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

**Deleted companies and restores** (Slice 60). A backup made before a company was deleted brings that company back. What happens then:

- The list of deleted companies has its own Docker volume (`deletions`), and `restore.sh` never empties it. A copy is in every backup, and the administrator who asked for a deletion has it by email. `restore.sh` joins three lists: the volume, the backup, and a file `deleted-companies.jsonl` next to the backup.
- When the application starts, it closes every restored company that is on the list and deletes it again within a few minutes. If it cannot read the list, it does not start; `docker compose logs api` says why.
- A company that was only waiting for its deletion when the backup was made is **on hold**: it stays closed and is not deleted, because the request may have been cancelled later. On its platform page, cancel the deletion; if the company really leaves, ask for the deletion again.
- **On a new server, use the newest list**, not only the one of the backup you restore. When you restore an older backup, take the list from the newest one first, in the same folder:

  ```bash
  age -d -i <age private key file> <newest backup.tar.age> | tar -xO deleted-companies.jsonl > deleted-companies.jsonl
  ```

  If the server was lost, deletions of the last day can be missing from every backup: compare with the emails "Proof of a deleted company", and ask for the deletion of such a company again.
- Restore only with `restore.sh`. After any other way of loading a database the application does not act on the list; it only reports the company as an error in its log.
- A message that a list is damaged names which one. Repair it from the copy in the newest backup or the emails: one JSON object per line. Never just empty it.

**A company was deleted by mistake**: do not restore the server, because every other company would lose its work since the backup. Restore a backup made **before** the deletion in a separate folder, as in the rehearsal below, without a newer list next to it. If the backup was made during the 90 days, the company is on hold there (closed; its owners can export, and an administrator can cancel the deletion); if it is older than the request, the company is simply open. Export its data there and give it to the company. The running server cannot take it back as it was: only its employees can be imported into a new company, from a spreadsheet.

**After a failed migration**: note the name of the backup the failed deploy made (its log shows it). Deploy the previous commit (`-f sha=<commit>`), then restore that backup with the two commands above. Everything entered since that backup is lost.

**Encrypted notes, one-time change at the first start** (Slice 63). The first start of a version with slice 63 encrypts the notes HR typed before and removes their readable text. The site answers nobody until it is done.

- **Before**: the deploy makes a backup by itself. Check that it did (`~/coresuite-backup`), and that you hold the `DATA_ENCRYPTION_KEY`.
- **No way back to an older version.** Older code would run, but show no notes. To go back, deploy the older commit and restore the backup from before, as after a failed migration (above). Everything entered since is lost. If people already worked with older code on the changed data, do not simply start the newer version again: notes that were answered or removed in between come back. Restore the backup, or check every candidate changed in that time.
- **The api does not start and names `App:DataEncryptionKey`**: the key in `.env` is not the one that encrypted the data. No note was changed. Put the right key back. Never delete anything to get past this message.
- **A warning says that the clean-up of old copies failed**: the notes are encrypted, but old copies may still lie in the table files. The next start tries again: `docker compose restart api`, not while a backup runs.
- **What stays readable**: backups from before, until they are deleted (7 days on the server, up to about 6 months on your computer; they are encrypted with `age`), PostgreSQL's write-ahead log until its files are reused, freed disk space until it is overwritten, and emails that were sent. A restored old backup is encrypted again by itself at its first start.

### Rehearsal

Do this once before relying on the backups, and again after larger changes.

1. Clone the repository into a new folder, for example `coresuite-rehearsal`, so that it gets its own volumes. Use the newest `main`, which is newer than the backup: this also tries the migration of an older version. Stop your local stack if it runs: both use the same ports.
2. Write an `.env` with the production `DATA_ENCRYPTION_KEY`, `DOMAIN=localhost`, **no `RESEND_API_KEY`**, and new values for the passwords (`ADMIN_PASSWORD` is not used: the accounts come from the backup). Get the images and restore your newest backup as above. Note how long it takes.
3. On `https://localhost`, sign in with the production administrator's password, open one person's tax and bank details, download one file, and open one candidate link that is still open, with its host replaced by `localhost`.
4. Delete the copy, because it holds real personal data: remove that stack with its volumes (`docker compose down -v` in the rehearsal folder only), then delete the folder with its `.env`.

## Metrics, logs and alerts (Grafana)

The stack includes Prometheus (metrics, kept 15 days), Loki (the api's logs, kept 7 days) and Grafana (dashboard **CoreSuite API**, log search under *Explore → Loki*, and alert rules shown under *Alerting*). Their configuration lives in `observability/` and is copied to `~/coresuite/observability` on every deploy.

Grafana is not on the internet: it listens on the server's loopback address only, and Caddy has no route to it. Open it through an SSH tunnel:

```bash
ssh -L 3000:127.0.0.1:3000 <VPS_USER>@<VPS_HOST>
```

then browse to `http://localhost:3000` and sign in as `admin` with `GRAFANA_ADMIN_PASSWORD`. The same works for a local stack without the tunnel.

Logs never contain tokens, names, email addresses, IRD or bank numbers or health text, only ids (Slice 18, AC-18.9). Every container's Docker log is capped at 10 MB × 3 files.

### Alert emails

With `RESEND_API_KEY` and `EMAIL_FROM` set, Grafana emails its alerts to `ADMIN_EMAIL` through the same Resend account; there is nothing else to set up. Without them (a test server, unless you switched its email on) alerts are shown in Grafana only. The sender's name says which server it is (`CoreSuite <DOMAIN>`), and the links in the email work only while the SSH tunnel is open.

An alert is emailed when it has lasted 2 minutes, again every 12 hours while it lasts, and once when it ends. The rules: the api sent no metrics for 5 minutes, more than 5% server errors, a failed email, slow responses, and a disk more than 80% full. `DatasourceError` means that Prometheus does not answer, so nothing is being watched.

**Send a test after the first deploy, and after every change of the Resend key or sender**: *Alerting → Contact points → Operator email → Test*. Nothing else shows that emails arrive.

**Disk more than 80% full**: look at what uses the space (`df -h /`, `docker system df`, `du -sh ~/coresuite-backup`). `docker image prune -a` removes unused images. Otherwise make the disk larger. At 90% Loki stops storing logs, and a full disk stops the database. If `df` shows enough free space, the `node_exporter` container has stopped: `docker compose up -d node_exporter`.

### Check from outside

The server cannot report that it is down itself. The workflow `outside-check.yml` runs on GitHub about every 30 minutes and fails when `https://<DOMAIN>/api/health` does not answer 200 (three tries, one minute apart), or when the newest backup on the server is 36 hours old or cannot be listed. GitHub emails you the failed run. What the run says about the site: `HTTP 503` means that the database does not answer (`docker compose ps postgres`, `docker compose logs --tail 50 postgres`), `HTTP 502` that the api is down (`docker compose logs --tail 50 api`), and `no answer` that the web server or the whole server is. **It is switched off** until a server runs permanently.

Switch it on, in PowerShell:

1. In GitHub, Settings → Environments, make the environment `monitoring` and allow only the branch `main` to use it. Do this **first**: a run would otherwise create it without that limit.
2. Make a key that can only list backups. It must be a new key, not the one that fetches them:

   ```powershell
   ssh-keygen -t ed25519 -f $HOME\.ssh\coresuite-backup-list   # no passphrase
   scp deploy/bootstrap-vps.sh $HOME\.ssh\coresuite-backup-list.pub root@<host>:/root/
   ssh root@<host> "bash /root/bootstrap-vps.sh <deploy-user> '' '' /root/coresuite-backup-list.pub"
   ```

3. Fill the environment. All but the second have the same values as in `production`; GitHub does not show those, so take them from your own notes, and build `VPS_KNOWN_HOSTS` as in "New VM", step 3:

   ```powershell
   gh secret set DOMAIN --env monitoring
   Get-Content $HOME\.ssh\coresuite-backup-list -Raw | gh secret set BACKUP_LIST_SSH_KEY --env monitoring
   gh secret set VPS_HOST --env monitoring
   gh secret set VPS_USER --env monitoring
   gh secret set VPS_KNOWN_HOSTS --env monitoring
   ```

4. Try it: `gh workflow run outside-check.yml`. It must be green. Then set `DOMAIN` to a wrong name, run it again, and check that GitHub's email about the failed run arrives (your GitHub settings, *Notifications → Actions*). Set `DOMAIN` right again.
5. Switch it on: `gh variable set OUTSIDE_CHECK --body on`. Off again: `gh variable set OUTSIDE_CHECK --body off`. Do that before you stop the server on purpose.

When you no longer want the check, also delete the line ending in `coresuite-backup-list` from `~/.ssh/authorized_keys` on the server.

Good to know:

- GitHub emails scheduled failures to the person who last changed the `cron` line, one email per failed run (up to 48 a day).
- **GitHub switches scheduled workflows off after 60 days without activity in a public repository**. Switch it on again under *Actions → Outside check*. Runs can also start late or be left out.
- The repository is public, so everyone can see that a run failed and why. Host names, addresses and keys are not shown.
- It does not see a database that is down while the api still runs, nor a Grafana or Resend that has stopped working.

## Secrets (GitHub environment `production`)

All production settings are secrets of the GitHub environment **`production`** (Settings → Environments). Its deployment branches are limited to `main`, so only the `deploy` job of a manual run on `main` can read them. On every deploy, `scripts/render-env.mjs` validates them on the runner, before any image is built, and `deploy/apply-env.sh` writes them to `~/coresuite/.env` (mode `600`, replaced in one step, values sent over SSH stdin). **Never edit `~/coresuite/.env` by hand**: the next deploy overwrites it. To change a value, change the secret and re-run the deploy.

The deploy job lives in the reusable workflow `deploy-app.yml`, and every caller of it passes `secrets: inherit`: without that the called job sees no secrets at all, not even those of its own environment. Inherit also hands it the **repository** secrets, which fill any name the environment leaves empty. So **no deploy secret may ever be a repository secret**: a repository `RESEND_API_KEY` would let test servers send real email without anyone having chosen it, a repository `VPS_USER` would override the `test` variable. The only repository secrets are `SONAR_TOKEN` and `INFRACOST_API_KEY`, which the deploy never reads.

| Secret | Required | Notes |
|---|---|---|
| `DOMAIN` | yes | Public host name served by Caddy, for example `hr.example.com`: no `https://`, port or path, never `localhost` (Caddy would then have no certificate for the real name and browsers show `ERR_SSL_PROTOCOL_ERROR`). After the stack restarts, the deploy job fails unless `https://<DOMAIN>/api/health` answers with a publicly trusted certificate. |
| `POSTGRES_PASSWORD` | yes | No `;`; avoid leading or trailing spaces and a leading quote (the api's connection string would read it differently). **Cannot be changed by a redeploy**: Postgres applies it only when the database is first created; the deploy stops if it differs from the running database's. |
| `POSTGRES_APP_PASSWORD` | yes | Password of `coresuite_app`, the restricted database role the application works with (`openssl rand -hex 24`). Must differ from `POSTGRES_PASSWORD` and contain no `;`; avoid leading or trailing spaces and a leading quote, as above. The application creates the role and sets this password at every start, so it **can** be changed: change the secret and deploy. |
| `ADMIN_EMAIL`, `ADMIN_PASSWORD` | yes | Only used at first set-up, when the database has no account yet: they create the first administrator. Changing them later creates no account and gives nobody a right; admins change their password in the app. `ADMIN_EMAIL` also receives Grafana's alerts and the messages about failed backups. Both stay required. |
| `DATA_ENCRYPTION_KEY` | yes | `openssl rand -base64 32`, exactly as printed (no surrounding spaces; the deploy refuses any other form). **Never change it once data exists**: the deploy stops if it differs from the running api's key. Keep an offline backup: GitHub secrets cannot be read back. |
| `GRAFANA_ADMIN_PASSWORD` | yes | Password of Grafana's `admin` user (`openssl rand -base64 24`). Grafana applies it only when its data volume is first created; after that, change it in Grafana itself. |
| `RESEND_API_KEY` | no | Sending-only key; without it email is off, Grafana's alert emails included. The free plan (100 emails a day) is enough: H&S link emails then stop at 80 a day and go on the next day. After moving to a plan without a daily limit, restart the api. |
| `EMAIL_FROM` | with `RESEND_API_KEY` | A plain address on a domain verified in Resend, without a name in front: the api does not start with `Name <address>`. |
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
