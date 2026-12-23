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

Status: **DRAFT** (2026-12-23; confirmed at this slice's own Gate 1a, after slice 43).

### Up and down
- **AC-44.1** Given no test server, when the human runs `test-server.yml` with `up` from `main`, then the server is created, the newest images with a successful CI run are deployed, and the run ends with `https://<host name>/api/health` answering 200.
- **AC-44.2** Given a test server is running, when `up` runs again, then Terraform changes nothing and the app is deployed again.
- **AC-44.3** Given a test server, when the human runs `down`, then `terraform destroy` removes it; given none, `down` succeeds and changes nothing.
- **AC-44.4** Given a second run starts while one is running, then it waits; it never runs at the same time.
- **AC-44.5** Given Azure has no Spot capacity, then `up` fails with Azure's message and the run summary says to start it again with the regular-VM option.

### Safety nets
- **AC-44.6** Every night (New Zealand time) a scheduled run destroys the test server if one exists, and reports what it removed.
- **AC-44.7** A run started from another branch than `main` gets neither Azure access nor the `test` secrets.

### Credentials and state
- **AC-44.8** The workflow signs in to Azure with OIDC; no Azure client secret exists in GitHub.
- **AC-44.9** The CI identity's role covers only the test resource group; creating a resource elsewhere fails.
- **AC-44.10** State is kept in the storage account with locking, versioning and no public access; the human's computer and CI see the same state.

### Cost on pull requests
- **AC-44.11** Given a pull request that changes a file under `deploy/terraform/`, then one Infracost comment shows the monthly cost of the test server and the difference from `main`, updated on new commits.
- **AC-44.12** Given a pull request that changes nothing there, then Infracost does not run.

## Open questions for Gate 1a
1. Nightly destroy at 23:00 New Zealand time? Default: yes.
2. Should `up` also run when the human pushes to a branch? Default: no, only by hand.
