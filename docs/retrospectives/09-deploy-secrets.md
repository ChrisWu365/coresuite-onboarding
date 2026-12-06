# Slice 09 retrospective: Managed deployment secrets

- **Slice doc**: `docs/slices/09-deploy-secrets.md` (ACs AC-09.1–09.10)
- **Branch(es)**: `feat/09-deploy-secrets`
- **Delivered**: 2026-12-06 (Human Gate 2 approved)

## 1. Human Steering & Architectural Decisions

- **Origin**: the human asked whether `RESEND_API_KEY` / `EMAIL_FROM` could be GitHub secrets, then challenged hand-editing the VPS `.env` as not modern practice. The slice moves *every* runtime secret, not only the Resend pair, so configuration does not live in two places.
- **Store**: GitHub Environment `production` (deployment branch `main`, no required reviewers) chosen over SOPS + age and an external secret manager (Vault, Doppler, Infisical): zero new tooling for a single VPS. A single maintainer approving each deploy would only add a click.
- **Guards** (Gate 1a): `DATA_ENCRYPTION_KEY` and `POSTGRES_PASSWORD` must never change through a redeploy. The deploy compares their hashes against the running containers (`docker inspect`) and stops before writing. A file of stored hashes on the VPS was rejected as extra state. The accepted gap: after `docker compose down`, nothing can be compared (documented in `deploy/README.md`).
- **`ADMIN_EMAIL` / `ADMIN_PASSWORD`** only seed the first admin; the human chose documentation over a guard.
- **Gate 1b**: the `VPS_*` SSH secrets move into `production` too, and no `.env.bak` (a second plaintext copy) is kept.
- **Gate 2 catch**: the pre-merge check (`gh api .../environments/production/secrets`) found the secrets created at repository level, not in `production`. The deploy would have worked, but without the branch isolation the environment exists for. The human moved them before the merge. Lesson: verify the *scope* of secrets, not only their names.
- **Design change during implementation**: the script tests run in the `sonar` job (with lcov coverage) plus a fork-PR fallback in `frontend`, not in a separate `deploy-scripts` job. This matches the existing "tests run once, in the sonar job" rule (`03-verification.md` §5).

## 2. Code Auditor Findings

| Severity | Location | Finding | Resolution |
|---|---|---|---|
| must-fix | `deploy/apply-env.sh` `running_hash` | Fail-open guard: a failing `docker ps` inside `$(...)` does not trip `set -e`, so the guard saw "no containers" and accepted any key or password | fixed: `\|\| return 1` on `ps` and `inspect`, callers `fail`. The tests use a failing fake `docker`, and a mutation check shows the new test failing without the fix |
| should-fix | `deploy/apply-env.test.mjs` | AC-09.6 (failed write keeps the old `.env`) was not tested | fixed: `.env.tmp` occupied by a directory |
| should-fix | `ci-cd.yml` deploy step | `docker-compose.yml` was copied before the guard, so a refused deploy still changed the server's compose file | fixed: the compose file is copied after `apply-env.sh` passes |
| should-fix | `.ai/current-plan.md` | Design notes named a `deploy-scripts` job that does not exist | fixed |
| nit | `docker-compose.yml:33` | A `POSTGRES_PASSWORD` with leading quotes or spaces is parsed differently by the Npgsql connection string | fixed: documented in `deploy/README.md`; no new validation rule without an AC |
| nit | `deploy/apply-env.sh` project label | The guard follows the Compose project name (folder name); a future `name:` would silently disable it | fixed: comment at the `project=` line |
| must-fix (CI, after the merge) | `scripts/render-env.mjs:66` | SonarCloud S8707 (path traversal): `writeFileSync` on a path from `argv`; the new-code security rating failed the gate, so the deploy was skipped (run 47638481342). Neither the auditor nor the local gates catch Sonar's taint rules | fixed on `fix/09-render-env-s8707`: the payload goes to stdout (redirected under `umask 077` by the workflow), the script refuses a terminal, and no path is opened |
| nit | `render-env.test.mjs` | The round trip uses the runner's Compose version, not the VPS's | not a defect: the `.env` double-quote escapes are stable across Compose v2 |

## 3. Drift & Tech Debt Watch

- **Guard blind after `docker compose down`**: revisit if production ever needs `down` (for example a host migration). Then add a hash file on the VPS or compare against the database volume.
- **AC-09.8** (a changed secret takes effect) is proven only by the first real deploy; it is listed in the plan's open items.
- **New runtime setting checklist** (plan environment facts): `.env.example`, `docker-compose.yml`, `render-env.mjs` lists, the render step's `env:`, `deploy/README.md`. Missing one silently drops the setting in production.
- **Post-merge outage (2026-12-07, fixed on `fix/09-domain-guard`)**: the first `production` deploy went green while the site was down. The `DOMAIN` secret was `localhost`, so Caddy served only its internal-CA site, the real host name failed the TLS handshake (`ERR_SSL_PROTOCOL_ERROR`) and the api's issuer became `https://localhost/`. The design only checked that secrets were present, never that they were plausible, and nothing checked the live site after `up -d`. Fix: `render-env.mjs` accepts only a bare public host name (AC-09.11), and the deploy job ends with a `/api/health` request that verifies the certificate (AC-09.12; no automated test, the deploy job is its own check). Audit nits on the fix (punycode TLDs rejected, reserved suffixes such as `.local` accepted, curl's worst case above 3 minutes) were fixed on the same branch. Lesson for future deploy changes: a green deploy needs a check of the live site, not just a container start.
- **SonarCloud S4036 hotspots** expected in `scripts/render-env.test.mjs` (`execFileSync('docker', …)`, `execFileSync(process.execPath, …)`) and `deploy/apply-env.test.mjs` (`spawnSync('bash', …)`); the human reviews them in the SonarCloud UI.

## 4. Time & Token Usage

```text
Session fa6233a6-8576-439d-a9d4-cf1067d480dc  2026-12-06 09:22Z → 2026-12-06 10:04Z (wall 42 min 14 s)
  First prompt: Read .ai/current-plan.md and execute the current slice
  Branches: main, feat/09-deploy-secrets
  Models: claude-opus-5-5
  Active 10 min 12 s | 40 requests | 43 tool calls | output 54,194 | fresh input 105,422 | cache read 4,134,814
  Wall split: active 10 min 12 s | waiting on the human 30 min 31 s | waiting on background work 1 min 31 s
  Time per tool: Bash 29× 0 min 48 s | Edit 7× 0 min 37 s | Write 5× 0 min 27 s | Agent 1× 0 min 0 s
```

| Sub-agent | Model | Run | Elapsed | Tokens | Tool calls |
|---|---|---|---|---|---|
| `backend-dev` | — | not used (no backend change) | | | |
| `frontend-dev` | — | not used (no frontend change) | | | |
| `code-auditor` | sonnet | audit | 1 min 32 s | 50,862 | 9 |

## 5. Diff Footprint

```text
Range: working tree (incl. untracked files) vs main

| Category | Files | Lines + / − |
|---|---|---|
| generated | 0 | +0 / −0 |
| tests | 0 | +0 / −0 |
| docs | 4 | +77 / −5 |
| production | 8 | +481 / −26 |

Hand-written production files: 8 (+481 / −26)
```

`diff-size.mjs` counts the two `*.test.mjs` files (302 lines) as production, because its test patterns cover only `backend/` and `frontend/`.
