# Slice 43: Terraform test server

## Goal
The human brings the app online on Azure for manual tests with one command, and deletes every resource that costs money with another, from their own computer (PRD §15).

## Scope
- Two Terraform configurations under `deploy/terraform/`:
  - `base`, created once and kept: the resource group and a monthly budget that emails the human.
  - `test-server`, created for a test and destroyed afterwards: network, firewall, static public IP with the Azure host name label, the VM and its disk.
- Cheap defaults, each a variable: Spot VM (with a switch for a regular one), Standard HDD disk, a VM size with 4 GB of memory, a nightly shutdown.
- cloud-init runs `deploy/bootstrap-vps.sh` at first start and authorises the deploy key, so nobody logs in by hand.
- Every server makes its own SSH host key; `apply` reads the public key through Azure's API (run command) and outputs the `VPS_KNOWN_HOSTS` line.
- `scripts/azure-prices.mjs`: ranks regions by the hourly price of the chosen VM sizes (Spot and regular) and the disk, from the Azure Retail Prices API. A report for the human; Terraform never picks the region itself.
- CI: `terraform fmt -check` and `terraform validate` for both configurations (no Azure sign-in), and the price script's tests in `scripts-tests`.
- `deploy/README.md`: install, sign in with `az login`, apply, deploy with the existing `deploy.yml`, test, destroy; what to do when Azure takes back a Spot VM; the certificate limit.

## Out of scope
Running Terraform in GitHub Actions, remote state, OIDC, a separate `test` GitHub environment, nightly destroy and Infracost (slice 44); AWS; picking the region automatically; a production server with real data; restoring backups onto a test server; fetching backups from a test server; DNS zones or a custom domain.

## Domain invariants
- No secret is committed: no key, password or state file in git. The state stays on the human's computer in this slice.
- `terraform destroy` of `test-server` leaves nothing that is billed by the hour. Only the `base` resources remain (the resource group and the budget, both free).
- A test server never holds real data: it starts with an empty database.
- The repository's other deploy rules stay as they are: `deploy.yml` deploys, `bootstrap-vps.sh` provisions.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-23, Gate 1a: budget US$10, nightly shutdown 22:00 New Zealand time, the `production` secrets point at the test server in this slice, Terraform rather than OpenTofu; AC-43.14 reworded and AC-43.16 added for the availability check). AC-43.3 and AC-43.12 changed at Gate 1b (human, 2026-12-23): a new host key per server, its public key read through Azure's API, instead of a fixed key. At Gate 2 preparation (human, 2026-12-23): AC-43.9 reworded (resources that accept tags), the default size is `Standard_D2als_v6`, and the firewall stays TCP only (no 443/udp).

### Creating and deleting a test server
- **AC-43.1** Given `base` exists and the human is signed in with `az login`, when they run `terraform apply` in `test-server`, then a VM is running and the output gives the host name and the `VPS_KNOWN_HOSTS` line.
- **AC-43.2** Given a test server exists, when the human runs `terraform destroy` in `test-server`, then the VM, disk, public IP, network and firewall are gone and the resource group holds nothing billed by the hour.
- **AC-43.3** Given the same label and region, every new test server has the same host name, so the `production` secrets `DOMAIN` and `VPS_HOST` are set once. Each server makes its own SSH host key on first start; `apply` outputs its `VPS_KNOWN_HOSTS` line, read through Azure's API with the human's sign-in (never by trusting the first SSH connection), and the README gives the one command that stores it in `production`.
- **AC-43.4** Given a new test server, when the human runs `deploy.yml` without any step on the server, then the deploy succeeds and `https://<host name>/api/health` answers 200 with a publicly trusted certificate.
- **AC-43.5** Running `terraform apply` twice in a row changes nothing the second time.

### Cost controls
- **AC-43.6** By default the VM is Spot with eviction policy `Deallocate` and the OS disk is Standard HDD; setting `spot = false` gives a regular VM of the same size.
- **AC-43.7** Every evening (New Zealand time) the VM is shut down and deallocated if it is still running.
- **AC-43.8** A monthly budget on the resource group emails the human at 50%, 80% and 100% of the amount (default US$10, a variable).
- **AC-43.9** Every resource that accepts tags in Terraform carries the tags `project`, `environment` and `managed-by = terraform`. The VM's OS disk takes none from azurerm and lies in the tagged resource group, deleted with the VM (human, 2026-12-23).
- **AC-43.10** Given Azure has no Spot capacity, then `apply` fails with Azure's message, and the README says to re-run with `spot = false` or later.

### Security
- **AC-43.11** The firewall allows inbound TCP 80 and 443 from anywhere and 22 for SSH, and nothing else. SSH accepts keys only, no passwords, and root cannot log in.
- **AC-43.12** The host's private key never leaves the VM: it is not an input, not in Azure's VM settings and not in the state. The deploy public key and the backup public keys are inputs read from files outside the repository; `.gitignore` excludes state files, plan files and `terraform.tfvars`. `terraform.tfvars.example` shows every variable without values.

### Price report
- **AC-43.13** Given VM sizes and a currency, when the human runs `node scripts/azure-prices.mjs`, then it lists regions from cheapest to most expensive with the Spot and regular hourly price per size and the monthly price of the disk.
- **AC-43.14** A region where a size has no Spot price shows it as missing, not as zero. If the price API does not answer, the script says so and exits non-zero.
- **AC-43.16** Given the human is signed in with `az`, then the report marks sizes the subscription may not use in a region (`az vm list-skus`), and for the five cheapest usable regions shows the free Spot and regular vCPU quota of the size's family (`az vm list-usage`). It says that Spot capacity is only known at `apply`. Not signed in, it prints the prices and says the availability check was skipped.

### Checks
- **AC-43.15** CI fails when a Terraform file is not formatted or a configuration does not validate.
