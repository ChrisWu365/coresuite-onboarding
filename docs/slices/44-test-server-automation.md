# Slice 44: Test server automation

## Goal
The human starts a test server with the app deployed, and deletes it, from one GitHub Actions workflow; a forgotten server is deleted every night; the cost of every Terraform change shows on its pull request (PRD §15). Builds on slice 43.

## Scope
- A workflow `test-server.yml`, started by hand with `up` or `down`:
  - `up`: `terraform apply` of `test-server`, then the existing deploy steps against the new server in the same run.
  - `down`: `terraform destroy` of `test-server`.
- Sign-in to Azure with OIDC (federated credentials): no Azure password or key stored in GitHub. The identity may change only the test resource group.
- Remote Terraform state in an Azure Storage account created by `base`, with state locking; the human's computer and CI use the same state.
- A separate GitHub environment `test` with its own secrets, so test servers never use production secrets. The deploy steps are shared between `deploy.yml` and `test-server.yml`, not copied.
- A scheduled run every night that destroys the test server if it exists.
- Infracost on pull requests that change `deploy/terraform/`: one comment with the monthly cost and the difference.
- `deploy/README.md`: the one-time set-up (OIDC identity, `test` environment, Infracost key) and the daily use.

## Out of scope
A production server with real data and its own Terraform; several test servers at once; AWS; picking the region automatically; cost policies that block a merge; drift detection; a test server per pull request.

## Domain invariants
- No long-lived cloud credential is stored in GitHub: Azure trusts the workflow through OIDC.
- The CI identity can change nothing outside the test resource group, and the state storage only through the state it holds.
- Two runs never change the test server at the same time: the workflow allows one at a time and the state is locked.
- Production secrets are never available to a test server run.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-23, Gate 1a: all recommended defaults).

### Up and down
- **AC-44.1** Given no test server, when the human runs `test-server.yml` with `up` from `main`, then the server is created, the newest commit with a successful CI run on `main` is deployed, and the run ends with `https://<fqdn>/api/health` answering 200 and the address in the run summary.
- **AC-44.2** Given a test server is running, when `up` runs again, then Terraform changes nothing and the app is deployed again (same secrets, so the encryption-key and database-password guards pass).
- **AC-44.3** Given a test server, when the human runs `down`, then `terraform destroy` removes it and the summary lists what was removed; given none, `down` succeeds and changes nothing.
- **AC-44.4** Given a run is in progress, when a second one starts (by hand or the schedule), then it waits and never runs at the same time; a running one is never cancelled (GitHub keeps at most one waiting run).
- **AC-44.5** Given Azure has no Spot capacity, then `up` fails with Azure's message and the run summary says to start it again with the input `spot` set to false.
- **AC-44.6** The host key for SSH comes from Terraform's output (read through Azure's API, AC-43.3), never from a first SSH connection or a stored secret.

### Safety nets
- **AC-44.7** Every night at 23:00 New Zealand time (cron in UTC: 22:00 during NZ standard time) a scheduled run destroys the test server if one exists and reports what it removed; with none it changes nothing and says so.
- **AC-44.18** (added on `fix/44-stopped-vm-down`, human, 2026-12-25) Given a test server whose VM is stopped (the 22:00 shutdown, which always comes before the nightly run, or a Spot eviction), when `down` runs, then it removes the server as for a running one: the run command is taken out of the state and Azure deletes it with the VM.
- **AC-44.8** A run started from another branch than `main` stops before any step runs: the `test` environment allows only `main`, and Azure trusts only that environment, so it gets neither Azure access nor the `test` secrets.
- **AC-44.9** Given a `test` environment variable or secret the run needs is missing, then the run fails before Azure is touched and names it (never its value).

### Credentials and state
- **AC-44.10** The workflow signs in to Azure with OIDC; no Azure client secret, password or storage key exists in GitHub.
- **AC-44.11** The CI identity (made by `base`) may change only the resource group `coresuite-test` and read and write the blobs of the state container; it cannot assign roles, and creating a resource in another group fails.
- **AC-44.12** Terraform state of `test-server` is kept in a storage account in its own resource group (made by `base`), with blob lease locking, versioning, soft delete, no public blob access and no shared-key access (Entra sign-in only); the human's computer and CI use the same state. `base`'s own state stays on the human's computer (it creates the storage).
- **AC-44.13** Production secrets are never available to a test-server run: it uses only the `test` environment; `deploy.yml` keeps using `production`.

### Shared deploy steps
- **AC-44.14** The deploy steps live in one reusable workflow called by `deploy.yml` and `test-server.yml`; `deploy.yml` behaves as before (same input, same checks, same messages, naming its environment).

### Cost of Terraform changes
- **AC-44.15** Given a push to `main` or a pull request that changes a file under `deploy/terraform/`, then Infracost shows the monthly cost of the test server and the difference from the commit before (push) or the base branch (pull request) in the run summary; on a pull request also as one comment, updated on new commits.
- **AC-44.16** Given a change that touches nothing under `deploy/terraform/`, then Infracost does not run.

### Set-up and use
- **AC-44.17** `deploy/README.md` describes the one-time set-up (apply `base` again, the `test` environment and its values, the Infracost key, moving the local `test-server` state to the storage account, removing the test-server values from the `production` secrets) and the daily use (`gh workflow run test-server.yml -f action=up`).

Verification: ACs 44.9, 44.11, 44.12 (resource settings) and 44.14-44.16 (logic) get automated tests (`terraform test` with mocks, node tests for extracted scripts). ACs 44.1-44.8, 44.10 and 44.15 against real Azure and GitHub are checked by the human's first real runs after the merge, as in slice 43.

## Gate 1a answers (human, 2026-12-23: defaults)
1. The CI identity (user-assigned managed identity, federated credential for this repository's `test` environment only, Contributor on `coresuite-test`) and the state storage are made by `base`, applied once more by the human. At Gate 1b both moved into one resource group `coresuite-ci` (not `coresuite-test`, so CI cannot change its own trust), and the role became a custom one (Contributor without deleting the group, budgets or role assignments).
2. The `test` environment has no Resend key: a test server sends no email; emails stay unsent in the outbox. Change (human, 2027-01-01): email can be switched on with two secrets, to test the email features (`deploy/README.md`, "Email on a test server").
3. Public values (public keys, `admin_username`, subscription / tenant / client ids) are `test` environment variables; private ones (`VPS_SSH_KEY`, database and admin passwords, `DATA_ENCRYPTION_KEY`, Grafana password, `INFRACOST_API_KEY`) are `test` environment secrets, separate from production's.
4. Nightly destroy at 23:00 New Zealand daylight time as a fixed UTC cron (22:00 during NZ standard time).
5. `up` takes one input, `spot` (default true), and deploys the newest commit with a successful CI run on `main`.
