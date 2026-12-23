# Slice 43 retrospective: Terraform test server

- **Slice doc**: `docs/slices/43-terraform-test-server.md` (ACs AC-43.1–43.16)
- **Branch(es)**: `feat/43-terraform-test-server`
- **Delivered**: 2026-12-23 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Terraform for on-demand test servers**: create for a test session, destroy afterwards, over keeping a stopped (deallocated) VM, because the human wants the industry practice and hands-on experience; the deallocated VM was offered as the cheaper-effort option (against the recommendation: deallocate the VM and add Terraform only once servers are rebuilt often)
- **Two slices**: 43 by hand from the developer machine, 44 automation (OIDC, remote state, workflow, nightly destroy, Infracost) (recommended)
- **Azure only, fixed region, free `cloudapp.azure.com` name** kept stable through the public IP's label, so `DOMAIN` / `VPS_HOST` are set once; no AWS, no automatic region picking (recommended)
- **Cheap defaults**: Spot with eviction `Deallocate` and a `spot = false` switch, Standard HDD, nightly shutdown 22:00 NZ, US$10 budget at 50/80/100 %, fresh empty database per server (recommended)
- **Prices as a report, not a decision**: `scripts/azure-prices.mjs` over the Retail Prices API, plus an availability check (`az vm list-skus`, `az vm list-usage`) that the human asked for at Gate 1a → AC-43.16 (recommended, availability check added by the human)
- **New SSH host key per server**, read back through Azure's run command (trusted channel), over a fixed key passed in cloud-init; the private host key never leaves the VM (against the recommendation: a fixed host key so `VPS_KNOWN_HOSTS` is set once)
- **Test servers set up for backups** with the existing public keys, because `deploy.yml` refuses a second deploy on a server without a backup recipient (recommended)
- **Default size `Standard_D2als_v6`** (the human's earlier choice, cheapest Spot in the live report among usable sizes), over the agent's `Standard_D2ls_v5`; B2s has no Spot price and is not offered to this subscription in eastus. The disk controller follows the size (NVMe for v6+) (against the recommendation: `Standard_D2ls_v5`)
- **AC-43.9 reworded** to "every resource that accepts tags in Terraform" (the OS disk takes none); firewall TCP only, no 443/udp (recommended)
- **Production GitHub secrets point at the test server** until a production server exists; slice 44 adds a separate `test` environment (recommended)

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `scripts/azure-prices.mjs:42` | Next-page check refused Azure's real `NextPageLink` (it carries `:443`); the fake hid it | fixed (`isPriceApi` parses the URL; fake sends `:443`; foreign host refused; confirmed live) |
| should-fix | `deploy/terraform/test-server/main.tf` | A change to `bootstrap-vps.sh` (`custom_data`) would replace a running server | fixed (`ignore_changes = [custom_data]`) |
| should-fix | `host-key.tf`, `deploy/README.md` | Troubleshooting pointed to the Serial console, which needs boot diagnostics and a password | fixed (`az vm run-command invoke … tail cloud-init-output.log`) |
| should-fix | `deploy/README.md` | PowerShell 5.1 writes UTF-16 key files; backslash paths are invalid HCL | fixed (`Out-File -Encoding ascii`, forward slashes) |
| should-fix | `cloud-init.yaml.tftpl` | First-boot apt could fail on the dpkg lock | fixed (`DPkg::Lock::Timeout "600"`) |
| should-fix | `tests/set_up.tftest.hcl` | Private-key refusal not tested with key-shaped input | fixed (age and OpenSSH private-key fixtures) |
| should-fix | `tests/fixtures/ssh-private-key.txt` (round 2) | Full PEM fixture could trip SonarCloud's secret rule | fixed (header line only; age fixture shortened too) |
| nit | `host-key.tf` | `sh -e` would abort on cloud-init exit 2 | fixed |
| nit | `cloud-init.yaml.tftpl` | `systemctl reload ssh` fails while socket-activated | fixed (`try-reload-or-restart`) |
| nit | `scripts/azure-availability.mjs` | Free regular vCPUs ignored the regional `cores` limit | fixed (lower of the two) |
| nit | `base/variables.tf`, README | Budget is in the billing currency, not always USD | fixed |
| nit | `deploy/terraform/.gitignore` | `*.tfvars.json` missing | fixed |
| nit | `test-server/variables.tf` | `coresuit-hr` label looks like a typo | not a defect (the earlier production host name; description says so) |

Round 3 (changes made during the live run: NVMe controller, RSA deploy key, closed regions): clean, two nits.

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| nit | `deploy/terraform/test-server/main.tf:102` | `_v[6-9]$` is case-sensitive and misses `_v10`+ | not a defect (no such size today; a wrong controller fails `apply` loudly with Azure's error) |
| nit | `scripts/azure-availability.mjs:45-48` | JSDoc did not say `restricted` also holds regions the subscription is not registered for | fixed |

## 3. Drift & Tech Debt Watch

- **Live-only ACs**: AC-43.2, 43.4 and 43.5 are verified only by the live run on 2026-12-23 (apply, deploy run 51245619597, health 200 with a Let's Encrypt certificate, re-plan no changes, destroy, empty group); AC-43.10 rests on the README. Revisit when slice 44 automates the cycle: the workflow then exercises them on every run.
- **RSA deploy key accepted**: the human's portal-made deploy key is RSA 3072; ed25519 stays the recommendation. The RSA test was added with the regex change and was not seen failing first. Revisit when the deploy key is rotated.
- **Exposed age private key**: the human pasted the classic age private key into the chat on 2026-12-23; it was not written anywhere, but should be treated as exposed. Make a new key pair before the next production backups; keep the old key offline for old backups.
- **SonarCloud hotspot S4036** (`scripts/azure-availability.mjs`, `az.cmd` via shell on Windows with arguments checked against `^[A-Za-z0-9_.-]+$`): the human marks it reviewed after the push.
- **Let's Encrypt limit** (5 certificates per name in 7 days): more than a few rebuilds a week will fail the deploy; slice 44's nightly destroy makes this more likely.
- **Local Terraform state** in `base/` and `test-server/` (gitignored, holds secrets); slice 44 moves it to remote state.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 2:09 = 44 min active + 1 h 25 min waiting on background work (one Main Session).

```text
Session 57a30022-b14c-4822-8b96-d77cfbd56c58  2026-12-22 20:46Z → 2026-12-23 08:42Z (wall 11 h 55 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/43-terraform-test-server
  Models: claude-opus-5-5
  Active 44 min 8 s | 109 requests | 90 tool calls | output 77,635 | fresh input 484,103 | cache read 15,443,043
  Wall split: active 44 min 8 s | waiting on the human 9 h 45 min | waiting on background work 1 h 25 min
  Time per tool: AskUserQuestion 1× 1 h 46 min | Bash 79× 23 min 48 s | Edit 2× 0 min 3 s | Agent 3× 0 min 0 s | Write 2× 0 min 0 s | SendMessage 1× 0 min 0 s | Read 1× 0 min 0 s
      1 h 46 min  AskUserQuestion: (no description)
       5 min 0 s  Bash: Initialise and plan the base configuration
       3 min 6 s  Bash: Re-run the tests and the live report with availability
      2 min 59 s  Bash: Delete the old resource group with the leftovers
      2 min 50 s  Bash: Run the price report with the live availability check
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `general-purpose` | opus | implementation (no backend/frontend code; `deploy/`, `scripts/`, CI) | ≈ 17 min | 154,706 | 46 |
| `code-auditor` | opus | audit | ≈ 5 min | 86,401 | 10 |
| `general-purpose` (continued) | opus | audit fixes | ≈ 4 min | 168,263 | 7 |
| `code-auditor` (fresh) | opus | second audit | ≈ 4 min | 56,710 | 7 |
| `code-auditor` (fresh) | opus | third audit (live-run changes) | 0 min 44 s | 29,044 | 5 |

### Improvement

- **Rework share**: 51 % = (168,263 + 56,710 + 29,044) / 495,124 sub-agent tokens.
- **Largest avoidable cost**: the fix run, 168,263 tokens (36 %). Its main cause was defects only visible against the live services (the price API's `:443` link, PowerShell 5.1 encodings, apt lock) that the builder could not exercise; most of its tokens were the continued agent re-reading its own long context, not the 7 tool calls. A fresh agent with the findings would likely have been cheaper (AGENTS.md §7 step 4 asks for one only above 50 tool calls and three files).
- **Result of the last change**: sub-agent budget (45 minutes or 60 tool calls): keep, because no run reached it (largest 46 tool calls, ≈ 17 min), none needed a stop-and-report, and must-fix findings stayed at one (slice 42: one).
- **One change for the next slice**: `git-committer` copies the brief's trailer lines verbatim and stops to ask if it disagrees, after it replaced the trailer on the slice 42 fix branch. File: `.claude/agents/git-committer.md`.

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 1 | +793 / −0 |
| docs | 5 | +184 / −2 |
| production | 30 | +1325 / −0 |

Hand-written production files: 30 (+1325 / −0)
```

The script counts the Terraform test files (`*.tftest.hcl`, fixtures, mocks) as production; only `scripts/azure-prices.test.mjs` is classed as tests.
