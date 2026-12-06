#!/usr/bin/env bash
# Replaces ~/coresuite/.env with the payload rendered by scripts/render-env.mjs (Slice 09). Run by the deploy job:
#   ssh <vps> 'bash ~/coresuite/apply-env.sh' < payload
# stdin: line 1 sha256 of DATA_ENCRYPTION_KEY, line 2 sha256 of POSTGRES_PASSWORD, then the .env body.
#
# Guards: the data encryption key and the database password must never change once the stack has run (data encrypted
# with the old key becomes unreadable; Postgres only applies its password when the database is first created). Their
# hashes are compared with the values the existing containers run with; on a mismatch nothing is written. With no
# containers (a new server, or after 'docker compose down') there is nothing to compare and the deploy continues.
# Secret values are never printed.
set -euo pipefail
cd "$(dirname "$0")"
umask 077

fail() { echo "apply-env: $*" >&2; exit 1; }

IFS= read -r want_key_hash || fail "empty payload."
IFS= read -r want_pg_hash || fail "payload has no database password hash."
[[ $want_key_hash =~ ^[0-9a-f]{64}$ && $want_pg_hash =~ ^[0-9a-f]{64}$ ]] || fail "malformed payload header."

# Written next to .env and renamed over it, so a failed write leaves the previous .env in place.
trap 'rm -f .env.tmp' EXIT
cat > .env.tmp
[[ -s .env.tmp ]] || fail "payload has no .env body."

# Compose names the project after this folder (docker-compose.yml sets no 'name:'); keep the two in step, or the guard
# finds no containers and lets any value through.
project="$(basename "$PWD" | tr '[:upper:]' '[:lower:]')"

# Prints the sha256 of variable $2 in the existing container of service $1; prints nothing if there is no container.
# Returns non-zero if docker cannot be queried: the caller fails closed (set -e does not apply inside $(...)).
running_hash() {
  local ids id
  ids="$(docker ps -aq --filter "label=com.docker.compose.project=$project" --filter "label=com.docker.compose.service=$1")" || return 1
  id="${ids%%$'\n'*}"
  [[ -n $id ]] || return 0
  local env
  env="$(docker inspect --format '{{range .Config.Env}}{{println .}}{{end}}' "$id")" || return 1
  printf '%s\n' "$env" | sed -n "s/^$2=//p" | head -n 1 | tr -d '\n' | sha256sum | cut -d ' ' -f 1
}

have="$(running_hash api App__DataEncryptionKey)" || fail "cannot query docker; nothing was changed on the server."
[[ -z $have || $have == "$want_key_hash" ]] || fail "DATA_ENCRYPTION_KEY in GitHub differs from the key the running stack uses. \
It must never change once data exists: data encrypted with the old key would be unreadable. \
Restore the previous value in the GitHub 'production' environment. Nothing was changed on the server."

have="$(running_hash postgres POSTGRES_PASSWORD)" || fail "cannot query docker; nothing was changed on the server."
[[ -z $have || $have == "$want_pg_hash" ]] || fail "POSTGRES_PASSWORD in GitHub differs from the password the existing database runs with. \
Postgres only applies it when the database is first created, so a redeploy cannot change it. \
Restore the previous value in the GitHub 'production' environment. Nothing was changed on the server."

chmod 600 .env.tmp
mv -f .env.tmp .env
trap - EXIT
echo "apply-env: .env updated."
