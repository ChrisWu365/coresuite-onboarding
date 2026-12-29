#!/usr/bin/env bash
# Restores a backup made by deploy/backup.sh into the Compose stack of this folder (Slice 36; runbook: deploy/README.md).
#
#   bash restore.sh <backup.tar.age> --identity <age key file> [--replace-existing] [--real-recovery]
#
# --replace-existing  the stack already holds data, and that data is to be replaced
# --real-recovery     email is switched on and people are to receive it; without this, a rehearsal could email real people
#
# Needs docker, age, docker-compose.yml and an .env whose DATA_ENCRYPTION_KEY is the one the backup was made with.
# Everything is checked before anything is changed. Messages give numbers and ids only.
set -euo pipefail
umask 077

# Git Bash would rewrite container paths such as /data; no host path is ever passed to docker.
docker() { MSYS_NO_PATHCONV=1 command docker "$@"; }

usage() { sed -n '4,7p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//' >&2; exit 2; }
fail() { echo "restore: $*" >&2; exit 1; }

backup="" identity="" replace="" real=""
while [[ $# -gt 0 ]]; do
  case "$1" in
    --identity) identity="${2:-}"; shift 2 || usage ;;
    --replace-existing) replace=yes; shift ;;
    --real-recovery) real=yes; shift ;;
    -*) usage ;;
    *) [[ -z $backup ]] || usage; backup="$1"; shift ;;
  esac
done
[[ -n $backup && -n $identity ]] || usage
[[ -f $backup ]] || fail "the backup file does not exist."
[[ -f $identity ]] || fail "the age key file does not exist."
backup="$(cd "$(dirname "$backup")" && pwd)/$(basename "$backup")"
identity="$(cd "$(dirname "$identity")" && pwd)/$(basename "$identity")"

# The scripts live in deploy/ in a checkout and next to docker-compose.yml on the server.
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
[[ -f $here/docker-compose.yml ]] || here="$(dirname "$here")"
cd "${COMPOSE_DIR:-$here}"
[[ -f docker-compose.yml ]] || fail "there is no docker-compose.yml in $PWD."

changing=""
# Next to the backup and not in /tmp, which is in memory on some systems. What a killed run left behind is decrypted data.
rm -rf "$(dirname "$backup")"/.restore-*
work="$(mktemp -d "$(dirname "$backup")/.restore-XXXXXX")"
finish() {
  local code=$?
  rm -rf "$work"
  if [[ $code -ne 0 ]]; then
    if [[ -n $changing ]]; then
      echo "restore: FAILED part way. The application is stopped; fix the cause and run the same command with --replace-existing." >&2
    else
      echo "restore: stopped, nothing was changed." >&2
    fi
  fi
}
trap finish EXIT

# --- Check the backup -----------------------------------------------------------------------------------------------
echo "restore: checking the backup ..."
if [[ -f $backup.sha256 && "$(sha256sum < "$backup" | cut -d ' ' -f 1)" != "$(tr -d '[:space:]' < "$backup.sha256")" ]]; then
  fail "the backup file is damaged (its checksum does not match)."
fi
# age authenticates every block, so a changed or cut-off file fails here and not half way through the restore.
age -d -i "$identity" < "$backup" > "$work/backup.tar" || fail "the backup cannot be opened: it is damaged, or this is not its key."
tar -C "$work" -xf "$work/backup.tar" || fail "the backup is damaged."
rm "$work/backup.tar"
for part in manifest document-keys db.dump storage.tar keys.tar; do
  [[ -f $work/$part ]] || fail "the backup is incomplete: $part is missing."
done
field() { sed -n "s/^$1 //p" "$work/manifest" | head -n 1; }
[[ "$(field format)" == 1 ]] || fail "this backup has a format this script does not know."
echo "restore: backup of $(field created), version $(field version)."

# --- Check the target -----------------------------------------------------------------------------------------------
# Asked of the api's own container definition, so .env quoting resolves exactly as it will for the application.
api_setting() { docker compose run --rm --no-deps -T --entrypoint printenv api "$1" < /dev/null 2> "$work/compose.log" | tr -d '\r\n'; }
data_key="$(api_setting App__DataEncryptionKey)" || { cat "$work/compose.log" >&2; fail "the api container definition cannot be read."; }
[[ "$(printf '%s' "$data_key" | sha256sum | cut -d ' ' -f 1)" == "$(field data-key-sha256)" ]] \
  || fail "DATA_ENCRYPTION_KEY in .env is not the key this backup was made with; personal details and files would be unreadable."
# printenv fails for a variable that is not set, which here also means: no email.
if [[ -z $real && -n "$(api_setting Resend__ApiKey || true)" ]]; then
  fail "email is switched on, so the restored copy could email real people. For a rehearsal remove RESEND_API_KEY from .env; for a real recovery add --real-recovery."
fi

docker compose up -d --wait postgres > /dev/null 2>&1 || fail "the database does not start."
psql_in() { docker compose exec -T postgres psql -U coresuite -d "$1" -v ON_ERROR_STOP=1 -At "${@:2}" < /dev/null; }
postgres="$(docker compose ps -q postgres)"
image="$(docker inspect --format '{{.Image}}' "$postgres")"
project="$(docker inspect --format '{{index .Config.Labels "com.docker.compose.project"}}' "$postgres")"
in_volume() { docker run --rm -i --network none -v "${project}_$1:/data" --entrypoint sh "$image" -c "$2"; }

tables="$(psql_in coresuite -c "SELECT count(*) FROM pg_tables WHERE schemaname IN ('hr', 'identity')")"
files="$(in_volume storage 'find /data -type f | wc -l' < /dev/null | tr -d ' \r')"
if [[ -z $replace && ($tables -ne 0 || $files -ne 0) ]]; then
  fail "this stack already holds data ($tables tables, $files files). To replace all of it, add --replace-existing."
fi

# --- The deleted companies (Slice 60) --------------------------------------------------------------------------------
# A backup brings back companies that were deleted after it was made. The application deletes them again when it starts,
# from this list: what this server knows, what the backup knows, and a newer list lying next to the backup.
[[ -f $work/deleted-companies.jsonl ]] || : > "$work/deleted-companies.jsonl"
beside="$(dirname "$backup")/deleted-companies.jsonl"
if [[ -f $beside ]]; then cat "$beside" > "$work/list-beside"; else : > "$work/list-beside"; fi
check_list() {
  # awk reads to the end: a 'grep -q' that stops early would end the pipe with an error and let the damage through.
  tr -d '\r' < "$work/$1" | awk 'NF && !/^{.*"tenantId":"[^"]+".*}$/ { bad = 1 } END { exit bad }' \
    || fail "the list of deleted companies $2 is damaged. Repair it first (deploy/README.md, Restoring)."
}
join_lists() {
  in_volume deletions 'cd /data && if [ -f deleted-companies.jsonl ]; then cat deleted-companies.jsonl; fi' < /dev/null > "$work/list-volume"
  check_list list-volume "in the volume"
  # awk also ends a last line that has no line break.
  awk 1 "$work/list-volume" "$work/deleted-companies.jsonl" "$work/list-beside" | tr -d '\r' | sed '/^$/d' | LC_ALL=C sort -u > "$work/list"
}
check_list deleted-companies.jsonl "in the backup"
check_list list-beside "next to the backup"
join_lists

# --- Restore --------------------------------------------------------------------------------------------------------
# The database goes into a second one first: if that fails, the existing data has not been touched.
echo "restore: loading the database ..."
psql_in postgres -c 'DROP DATABASE IF EXISTS coresuite_restore' -c 'CREATE DATABASE coresuite_restore' > /dev/null
# --no-privileges: the dump grants rights to the application role, which a new server does not have yet (pg_dump saves no
# roles). The api creates the role and grants its rights at every start (Slice 30).
docker exec -i "$postgres" pg_restore -U coresuite -d coresuite_restore --exit-on-error --no-privileges < "$work/db.dump" 2> "$work/load.log" || {
  # The full message can quote a row, so only the kind of error and the table are shown.
  sed -n -e 's/^\(pg_restore: error: COPY failed for table "[^"]*"\).*/\1/p;t' -e '/^pg_restore: error/p' "$work/load.log" >&2
  fail "the database could not be loaded."
}

changing=yes
echo "restore: replacing the data ..."
docker compose stop api web > /dev/null 2>&1
# Again, now that nothing writes it any more: a company may have been deleted while the database was being loaded.
join_lists
for volume in storage keys; do
  in_volume "$volume" 'find /data -mindepth 1 -delete && tar -C /data -xf -' < "$work/$volume.tar"
done
# The application runs as another user than this container: the list gets the owner of the uploaded files.
owner="$(in_volume storage 'stat -c %u:%g /data' < /dev/null | tr -d ' \r')"
in_volume deletions "cd /data && cat > new.jsonl && chmod 644 new.jsonl && mv new.jsonl deleted-companies.jsonl && chown $owner . deleted-companies.jsonl" < "$work/list"
# Tells the application at its next start that this is a restored database. Only then does it act on the list, and it
# puts open deletions on hold, because they may have been cancelled after the backup (AC-60.21, AC-60.22).
psql_in coresuite_restore -c 'CREATE SCHEMA IF NOT EXISTS restore' -c 'CREATE TABLE IF NOT EXISTS restore.marker ()' > /dev/null
psql_in postgres -c 'DROP DATABASE IF EXISTS coresuite WITH (FORCE)' -c 'ALTER DATABASE coresuite_restore RENAME TO coresuite' > /dev/null

# --- Compare with the numbers saved in the backup, before the application starts and changes them -------------------
echo "restore: comparing with the backup ..."
wrong=0
compared=0
while read -r table expected; do
  # Names come from the backup and end up in SQL: plain or quoted identifiers only.
  [[ $table =~ ^[a-z_]+\.(\"[A-Za-z0-9_]+\"|[a-z0-9_]+)$ && $expected =~ ^[0-9]+$ ]] || fail "the backup lists an unexpected table name."
  actual="$(psql_in coresuite -c "SELECT count(*) FROM $table")"
  compared=$((compared + 1))
  if [[ $actual != "$expected" ]]; then
    echo "restore: $table has $actual rows, the backup has $expected." >&2
    wrong=$((wrong + 1))
  fi
done < <(sed -n 's/^table //p' "$work/manifest")

# The list saved in the backup, not a query: the table may look different in another version.
in_volume storage 'cd /data && find . -type f' < /dev/null | tr -d '\r' | sed 's|^\./||' | LC_ALL=C sort > "$work/present"
missing="$(LC_ALL=C comm -23 "$work/document-keys" "$work/present" | wc -l | tr -d ' ')"
[[ $compared -gt 0 && $wrong -eq 0 && $missing -eq 0 ]] \
  || fail "the restored data differs from the backup ($wrong of $compared tables, $missing missing files)."
echo "restore: $compared tables and $(wc -l < "$work/document-keys" | tr -d ' ') document files match the backup."

echo "restore: $(wc -l < "$work/list" | tr -d ' ') deleted companies are on the list; the application deletes them again if this backup brought them back."
echo "restore: starting the application ..."
docker compose up -d > /dev/null 2>&1 || fail "the data is restored, but the application does not start (docker compose logs api)."
changing=""
echo "restore: done. Sign in and check one person's details, one file and one open link (deploy/README.md)."
