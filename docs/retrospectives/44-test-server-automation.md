# Slice 44 retrospective: Test server automation

- **Slice doc**: `docs/slices/44-test-server-automation.md` (ACs AC-44.1–44.17)
- **Branch(es)**: `feat/44-test-server-automation`
- **Delivered**: 2026-12-24 (Human Gate 2 approved, with the improvement change)

## 1. Human Steering & Architectural Decisions

- **Pipeline first**: main's run 51296129671 (slice 43 merge) failed only in `sonar`: SonarCloud reports `terraform:S6329`, `terraform:S6378` and `javascript:S4036` as vulnerabilities, not hotspots, so the new-code security rating failed the gate. The human accepted all three in SonarCloud (the public IP is needed, the VM calls no Azure API, `az.cmd` through `PATH` was reviewed in slice 43) instead of an unused VM identity; attempt 3 green (recommended).
- **Cost on pushes, not only pull requests**: changes are merged locally and pushed, so a pull-request-only Infracost would never run; chosen: run summary on pushes to `main` plus a comment on pull requests (recommended).
- **CI identity and state outside the test group**: `base` makes resource group `coresuite-ci` with the state storage and the identity, so the CI role on `coresuite-test` cannot edit its own trust or delete the state (recommended).
- **Narrow custom role** over plain Contributor: Contributor minus deleting the resource group, budgets and role assignments (recommended).
- **No Resend key on test servers**, public values as `test` variables, private ones as `test` secrets (recommended).
- **`INFRACOST_API_KEY` as a repository secret**, correcting the Gate 1a answer: branch runs cannot reach `test` (recommended).
- **Fixed storage account name** `coresuitetfstate7k2q` in `base` and the backend block (recommended).
- **Nightly destroy** at `0 10 * * *` UTC (23:00 NZDT / 22:00 NZST); `up` takes only `spot` (recommended).
- Implementer's deviation kept: `resource_provider_registrations = "none"` in `test-server`, because the group-scoped CI role cannot register providers; the README lists the providers the human registers once.

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `.github/workflows/infracost.yml:36,62` | `scripts/infracost-diff.sh` called directly; committed as 100644 (`core.fileMode` false), so "Permission denied" on the runner | fixed: `bash scripts/infracost-diff.sh`; test forbids direct `*.sh` calls |
| should-fix | `.github/workflows/test-server.yml:68` | missing-value check named `ARM_*` / `TF_VAR_*`, not the `test` environment's names | fixed: checks `AZURE_*`, `VPS_USER`; test compares with the README's `gh ... set --env test` names |
| should-fix | `.github/workflows/test-server.yml:122` | `terraform state list` fails on a never-written remote state, so `down` / the schedule before the first `up` would fail (AC-44.3) | fixed: `terraform state pull` + `scripts/state-summary.mjs` (tested: no state, empty, resources, not JSON) |
| should-fix | `scripts/infracost-diff.sh:10-17` | baseline and current projects priced from different paths, so `infracost diff` might match nothing | fixed: each breakdown runs from its checkout root with the same relative path |
| should-fix | `deploy/terraform/test-server/versions.tf:25` | `resource_provider_registrations = "none"` needs the providers registered | fixed: README step names them |
| nit | `.github/workflows/infracost.yml:67` | `--github-token` on the command line | not a defect: the CLI documents no environment variable; the value comes from `env` and is masked |
| nit | `scripts/infracost-diff.sh:5` | claimed regular-rate pricing, unverified | fixed: `infracost.tfvars` sets `spot = false`, shown as an upper bound |
| nit | `scripts/render-env.test.mjs:188` | optional `inputs.domain ||` allowed for every name | fixed: DOMAIN only (second audit: assertion as strict as on `main`) |
| nit | `.github/workflows/test-server.yml:25` | a waiting manual run can replace the waiting nightly destroy | fixed: README and comment say so |
| nit | `.github/workflows/infracost.yml:69` | a fork's read-only token fails `infracost comment` | not a defect: single-owner repository, no fork pull requests |

## 3. Drift & Tech Debt Watch

- **Nothing ran against Azure, GitHub or Infracost**: OIDC sign-in of Terraform and the backend, environment secrets in the called `deploy-app.yml`, `terraform state pull` printing nothing for a never-written blob, Infracost resolving `file()` paths and matching project names. The human's first `up`, `down` and the first push touching `deploy/terraform/` are the proof (AC-44.1–44.8, 44.10, 44.15); any failure there goes on a `fix/44-*` branch.
- **Sonar on the merge run**: the new Terraform (storage account, identity, role) and workflows may raise Sonar rules reported as vulnerabilities, as slice 43's did. Trigger: a red `sonar` job on the merge run; review each finding, then fix it or have the human accept it.
- **The custom role is still broad inside `coresuite-test`**: CI can create or delete any resource in that group (not the group, its budget or role assignments); acceptable for a group that holds only the test server. Revisit when production gets its own Terraform.
- **Stray `backend/tests/TestResults`** (untracked, from before this session; 793 lines in the footprint's "tests" row): not part of the slice, not committed. Trigger: if it appears again, add it to `.gitignore`.

## 4. Efficiency & Next Improvement

### Usage

- **Agent time**: 0:52 = 10 min active + 42 min waiting on background work (one Main Session, measured before Gate 2).

```text
Session 2cd80f5d-0b6d-4db2-b452-c6e59c4e9ed0  2026-12-23 09:21Z → 2026-12-23 10:32Z (wall 1 h 10 min)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/44-test-server-automation
  Models: claude-opus-5-5
  Active 10 min 16 s | 41 requests | 32 tool calls | output 38,507 | fresh input 120,270 | cache read 4,380,136
  Wall split: active 10 min 16 s | waiting on the human 18 min 57 s | waiting on background work 41 min 35 s
  Time per tool: Bash 25× 2 min 12 s | Agent 3× 0 min 1 s | Read 2× 0 min 0 s | SendMessage 1× 0 min 0 s
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `general-purpose` | sonnet | implementation (no backend/frontend code; `deploy/`, `scripts/`, CI) | ≈ 13 min | 128,709 | 24 |
| `code-auditor` | sonnet | audit | ≈ 4 min | 79,628 | 12 |
| `general-purpose` (continued) | sonnet | audit fixes | ≈ 7 min | 144,033 | 6 |
| `code-auditor` (fresh) | sonnet | second audit | ≈ 3 min | 43,640 | 8 |

### Improvement

- **Rework share**: 47 % = (144,033 + 43,640) / 396,010 sub-agent tokens (slice 43: 51 %).
- **Largest avoidable cost**: the main pipeline failure of slice 43: two `sonar` re-runs and two human round trips, because Terraform and `PATH` findings that SonarCloud counts as vulnerabilities were not named at slice 43's Gate 2. In this slice: the resumed fix run (144k tokens for 6 tool calls, mostly its carried context).
- **Result of the last change**: `git-committer` copies the brief's trailers verbatim (`.claude/agents/git-committer.md` step 5): judged at this slice's commit; the result goes into `.ai/current-plan.md` for the next retrospective. Sub-agent budget (45 min / 60 tool calls): keep, largest run 24 tool calls, must-fix findings one (slice 43: one).
- **One change for the next slice**: at Human Gate 2 of a slice that adds Terraform or a script that runs a command through `PATH`, list the Sonar rules SonarCloud reports as vulnerabilities (`terraform:S6329`, `terraform:S6378`, `javascript:S4036`) that the new code will raise, so the human can accept them right after the push instead of after a red run. File: `docs/rules/reference/tests-and-briefs.md` (checks for planning and briefs).

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 1 | +793 / −0 |
| docs | 3 | +101 / −35 |
| production | 23 | +1131 / −167 |

Hand-written production files: 23 (+1131 / −167)
```

The "tests" row is the stray `backend/tests/TestResults` (not committed, §3); `*.test.mjs` and `*.tftest.hcl` count as production (`scripts/diff-size.mjs`).
