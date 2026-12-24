# Slice 09: Managed Deployment Secrets

## Goal
The deploy job writes the VPS `~/coresuite/.env` from GitHub `production` Environment secrets on every deploy, so nobody edits production settings by hand (PRD §6).

## Scope
- GitHub Environment `production` on the `deploy` job; every runtime setting of `.env.example` becomes an environment secret (required: `DOMAIN`, `POSTGRES_PASSWORD`, `ADMIN_EMAIL`, `ADMIN_PASSWORD`, `DATA_ENCRYPTION_KEY`; optional: `RESEND_API_KEY`, `EMAIL_FROM`).
- A validated, atomic `.env` render on the VPS (values over SSH stdin, mode `600`, temp file + rename), plus `IMAGE_REPO` / `IMAGE_TAG` as today.
- Guards against the values that must not change once data exists.
- `deploy/bootstrap-vps.sh`, `.env.example` and the workflow comments updated; a one-time migration runbook (copy today's VPS values into GitHub, first deploy).

## Out of scope
- An external secret manager (Vault, Doppler, Infisical) or SOPS; secrets for the local and E2E stacks (they keep using the local `.env`); automatic rotation of the database password or the data encryption key (data key rotation does not exist yet, see the plan's environment facts); GitHub's own repository settings, which the human configures in the GitHub UI.

## Acceptance Criteria

Status: **CONFIRMED** (human, 2026-12-06). Tests reference these IDs (`docs/rules/03-verification.md` §6).

Decisions (human, Human Gate 1a, all recommended defaults): no manual approval per deploy, the `production` environment is limited to the `main` branch instead; the data encryption key guard (AC-09.7) is in scope and the same guard covers `POSTGRES_PASSWORD` (AC-09.10), real password rotation stays out of scope; `ADMIN_EMAIL` / `ADMIN_PASSWORD` only seed the first admin, which the documentation states (AC-09.9); the human copies today's VPS values into GitHub before the merge, and a missing value fails the first deploy safely (AC-09.3).

- **AC-09.1** Given every required secret set in the `production` environment, When the deploy job runs, Then the VPS `~/coresuite/.env` contains exactly those values plus `IMAGE_REPO` and `IMAGE_TAG`, has mode `600`, and the stack starts with them.
- **AC-09.2** Secret values never appear in the job log, in a process argument list on the runner or the VPS, or in the repository; they reach the VPS over SSH stdin only.
- **AC-09.3** Given a required secret missing or empty, When the deploy job runs, Then it fails before connecting to the VPS, names the missing secret (name only, never a value), and the running stack and existing `.env` are untouched.
- **AC-09.4** Given `RESEND_API_KEY` unset, Then email is off as today; given `RESEND_API_KEY` set without `EMAIL_FROM`, Then the deploy fails before connecting to the VPS.
- **AC-09.5** Given values containing `$`, quotes, `#`, spaces or `=`, Then Compose resolves them unchanged; given a value with a line break, or a `POSTGRES_PASSWORD` containing `;`, Then the deploy fails before connecting to the VPS.
- **AC-09.6** The new `.env` replaces the old one atomically: if writing it fails, the previous `.env` and the running stack are unchanged.
- **AC-09.7** Given `DATA_ENCRYPTION_KEY` in GitHub differs from the key the VPS currently runs with, When deploying, Then the deploy stops before changing anything and says the key must never change once data exists (the value itself is never printed; the comparison uses a hash computed on the VPS).
- **AC-09.8** Given a changed `RESEND_API_KEY`, `EMAIL_FROM` or `DOMAIN`, When redeploying, Then the new value is in effect after the deploy (rotation is a redeploy).
- **AC-09.9** `deploy/bootstrap-vps.sh` no longer creates a hand-edited `.env` template, the deploy no longer requires a pre-existing `.env`, and the documentation lists every secret, which ones are required, that `ADMIN_EMAIL` / `ADMIN_PASSWORD` only create the first admin (changing them later changes no existing account), and the one-time migration steps.
- **AC-09.10** Given `POSTGRES_PASSWORD` in GitHub differs from the password the existing database runs with, When deploying, Then the deploy stops before changing anything and says the database password cannot be changed by a redeploy (value never printed; hash comparison on the VPS).
- **AC-09.11** (added 2026-12-07, after the first `production` deploy served only `localhost`) Given `DOMAIN` is not a bare public host name (`localhost` or any name without a dot, a reserved suffix such as `.local`, `.internal` or `.test`, a scheme, port, path, spaces or an IP address), When the deploy job runs, Then it fails before connecting to the VPS and names `DOMAIN` (never its value).
- **AC-09.12** (added 2026-12-07) Given the stack was restarted, When `https://<DOMAIN>/api/health` does not answer 200 with a certificate trusted by the public CAs within about 3 minutes, Then the deploy job fails. (Covered by the deploy job itself, not by an automated test: it is only observable against the real VPS.)
- **AC-09.13** (added 2026-12-24, after a test server's api crash-looped on an invalid key) Given `DATA_ENCRYPTION_KEY` is not the base64 of exactly 32 bytes as `openssl rand -base64 32` prints it (including surrounding spaces or missing padding), When the deploy job runs, Then it fails before connecting to the VPS and names the secret, never its value. The test-server `up` runs the same rules before Azure is touched.
