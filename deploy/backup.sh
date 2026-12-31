#!/usr/bin/env bash
# Makes one encrypted backup of the running stack (Slice 36): the database, the uploaded files, the sign-in keys and the list
# of deleted companies (Slice 60).
#   nightly:         systemd timer coresuite-backup (installed by deploy/bootstrap-vps.sh)
#   before a deploy: bash ~/coresuite/backup.sh --deploy      (deploy.yml; an empty server has nothing to back up)
#
# Result: ~/coresuite-backup/coresuite-<UTC time>.tar.age, encrypted with age for the public key in recipient.txt. The
# private key is never on this server, so the server can make backups but cannot open them. DATA_ENCRYPTION_KEY is not
# in the backup either (only its sha256, to recognise a wrong key at restore). See deploy/README.md.
#
# Messages name steps, counts and ids only, never a secret, a name or an address.
set -euo pipefail
umask 077

# Git Bash would rewrite container paths such as /data; no host path is ever passed to docker.
docker() { MSYS_NO_PATHCONV=1 command docker "$@"; }

APP_DIR="${COMPOSE_DIR:-$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)}"
BACKUP_DIR="${BACKUP_DIR:-$HOME/coresuite-backup}"
# Fixed, never taken from the environment: the real Resend key is sent to this address.
RESEND_URL="https://api.resend.com/emails"
# Compose names the project after the folder (docker-compose.yml sets no 'name:'), as in apply-env.sh.
project="${COMPOSE_PROJECT_NAME:-$(basename "$APP_DIR" | tr '[:upper:]' '[:lower:]')}"
KEEP=7
KEEP_DAYS=7
TRIES=3
FETCH_LIMIT_DAYS=7

mode="${1:-}"
[[ -z $mode || $mode == --deploy ]] || { echo "usage: backup.sh [--deploy]" >&2; exit 2; }

step="starting"
work=""
partial=""

# Prints the id of the service's container (any state with $2 = all); fails when docker cannot be queried.
container() {
  local ids flags=(-q)
  [[ ${2:-} == all ]] && flags=(-aq)
  ids="$(docker ps "${flags[@]}" --filter "label=com.docker.compose.project=$project" --filter "label=com.docker.compose.service=$1")" || return 1
  printf '%s' "${ids%%$'\n'*}"
}

# Prints one environment variable of the api container; nothing when the container or the variable does not exist.
api_env() {
  local id env
  id="$(container api all)" || return 1
  [[ -n $id ]] || return 0
  env="$(docker inspect --format '{{range .Config.Env}}{{println .}}{{end}}' "$id")" || return 1
  printf '%s\n' "$env" | sed -n "s/^$1=//p" | head -n 1 | tr -d '\r\n'
}

json_escape() { sed -e 's/\\/\\\\/g' -e 's/"/\\"/g'; }

# Sends one message to ADMIN_EMAIL through Resend. Never fails the caller: without email the result file still says it.
notify() {
  local key from to body
  key="$(api_env Resend__ApiKey)" && from="$(api_env Resend__From)" && to="$(api_env ADMIN_EMAIL)" || return 0
  if [[ -z $key || -z $from || -z $to ]]; then
    echo "backup: email is switched off, no message was sent." >&2
    return 0
  fi
  body="$(printf '{"from":"%s","to":["%s"],"subject":"%s","text":"%s"}' \
    "$(printf '%s' "$from" | json_escape)" "$(printf '%s' "$to" | json_escape)" "$1" "$2")"
  # The key and the addresses go through stdin and a pipe, never onto a command line that other processes can list.
  if ! curl --config <(printf 'header = "Authorization: Bearer %s"\n' "$(printf '%s' "$key" | json_escape)") \
    --silent --fail --output /dev/null --max-time 20 \
    --header 'Content-Type: application/json' --data-binary @- "$RESEND_URL" <<< "$body"; then
    echo "backup: the message could not be sent." >&2
  fi
}

finish() {
  local code=$?
  trap - EXIT
  [[ -z $work ]] || rm -rf "$work"
  [[ -z $partial ]] || rm -f "$partial" "$BACKUP_DIR/$name.sha256"
  if [[ $code -ne 0 ]]; then
    echo "backup: FAILED while $step. Earlier backups are unchanged." >&2
    [[ ! -d $BACKUP_DIR ]] || echo "failed $(date -u +%Y-%m-%dT%H:%M:%SZ) while $step" > "$BACKUP_DIR/last-result"
    notify "CoreSuite backup failed" "The backup failed while $step. Earlier backups are unchanged. On the server, see: journalctl -u coresuite-backup, or run backup.sh by hand (deploy/README.md)."
  fi
  exit "$code"
}
trap finish EXIT

fail() { echo "backup: $*" >&2; exit 1; }

volume_exists() { [[ -n "$(docker volume ls -q --filter "name=^${project}_$1\$")" ]]; }

# --- Is there something to back up? ---------------------------------------------------------------------------------
step="looking for the running stack"
postgres="$(container postgres)" || fail "cannot query docker."
if [[ -z $postgres ]]; then
  # A stopped stack still holds data, and a deploy would migrate it: that is not an empty server.
  volumes="$(docker volume ls -q)" || fail "cannot query docker."
  if [[ $mode == --deploy ]] && ! grep -qx "${project}_pgdata" <<< "$volumes"; then
    trap - EXIT
    echo "backup: new server without a database, nothing to back up."
    exit 0
  fi
  fail "the database is not running. Start it (cd $APP_DIR && docker compose start postgres) and try again."
fi

step="checking the backup set-up"
recipient="$BACKUP_DIR/recipient.txt"
if ! command -v age > /dev/null || [[ ! -f $recipient ]] || ! grep -q '^age1' "$recipient"; then
  fail "this server is not set up for backups. Run deploy/bootstrap-vps.sh again with the backup key (deploy/README.md, 'Backups')."
fi
for volume in storage keys; do
  # Checked first: 'docker run -v' would silently create a missing volume and back up nothing.
  volume_exists "$volume" || fail "the volume ${project}_$volume does not exist."
done

step="waiting for another backup to finish"
exec 9> "$BACKUP_DIR/.lock"
flock -w "${LOCK_WAIT:-600}" 9 || fail "another backup is still running."
# Left over from a run that was killed; the lock proves nobody is using them.
rm -rf "$BACKUP_DIR"/.work-* "$BACKUP_DIR"/.partial-*
work="$(mktemp -d "$BACKUP_DIR/.work-XXXXXX")"

# The database's own image has tar and is always present, so nothing is pulled and no container is added to the stack.
image="$(docker inspect --format '{{.Image}}' "$postgres")"
in_volume() { docker run --rm --network none -v "${project}_$1:/data:ro" --entrypoint "$2" "$image" "${@:3}"; }

step="checking the free disk space"
db_kb="$(docker exec "$postgres" psql -U coresuite -d coresuite -Atc 'SELECT pg_database_size(current_database()) / 1024')"
files_kb="$(in_volume storage du -sk /data | cut -f 1)"
free_kb="$(df -Pk "$BACKUP_DIR" | awk 'NR == 2 { print $4 }')"
# The working copy and the encrypted file exist side by side. Postgres shares this disk and must never run out of space.
need_kb=$(((db_kb + files_kb) * 2 + 1048576))
[[ $free_kb -ge $need_kb ]] || fail "not enough free disk space ($((free_kb / 1024)) MB free, $((need_kb / 1024)) MB needed)."

# --- Copy -----------------------------------------------------------------------------------------------------------
# One pass over the dumped rows: "<table> <rows>" per table, and the storage key of every document. Reading the dump
# instead of the live database makes the numbers describe exactly the saved state.
inspect_dump() {
  docker exec -i "$postgres" pg_restore --data-only -f - < "$work/db.dump" | awk -F '\t' -v keys="$work/document-keys" '
    !copying && /^COPY .* FROM stdin;$/ {
      split($0, head, " "); table = head[2]; rows = 0; copying = 1; column = 0
      if (table == "hr.documents") {
        list = $0; sub(/^[^(]*\(/, "", list); sub(/\).*$/, "", list)
        n = split(list, names, ", ")
        for (i = 1; i <= n; i++) if (names[i] == "storage_key") column = i
        if (!column) exit 3
      }
      next
    }
    copying && $0 == "\\." { print table, rows; copying = 0; next }
    copying { rows++; if (column) print $column > keys }
  '
}

copied=""
for ((try = 1; try <= TRIES; try++)); do
  step="saving the database"
  docker exec "$postgres" pg_dump -U coresuite -d coresuite --format=custom > "$work/db.dump"
  : > "$work/document-keys"
  step="reading the saved database"
  inspect_dump > "$work/tables"
  grep -q '^hr\.documents ' "$work/tables" || fail "the saved database has no hr.documents table."

  # The files come after the database: whatever it records was written before. A file replaced meanwhile is deleted by
  # the api, though, so the copy counts only when every recorded file is in it.
  step="saving the uploaded files"
  if in_volume storage tar -C /data -cf - . > "$work/storage.tar"; then
    tar -tf "$work/storage.tar" | sed 's|^\./||' | LC_ALL=C sort > "$work/files"
    LC_ALL=C sort -o "$work/document-keys" "$work/document-keys"
    missing="$(LC_ALL=C comm -23 "$work/document-keys" "$work/files" | wc -l)"
    if [[ $missing -eq 0 ]]; then copied=yes; break; fi
    echo "backup: $missing document file(s) are missing from the copy (try $try of $TRIES)." >&2
  else
    echo "backup: the files changed while they were copied (try $try of $TRIES)." >&2
  fi
done
step="checking that every document has its file"
[[ -n $copied ]] || fail "documents without a file after $TRIES tries."

step="saving the sign-in keys"
in_volume keys tar -C /data -cf - . > "$work/keys.tar"

# After the database: a company that is deleted in between is still in the dump, and then also on the list, so a restore
# deletes it again (AC-60.21). No volume means that no version with the list has run here yet.
step="saving the list of deleted companies"
: > "$work/deleted-companies.jsonl"
if volume_exists deletions; then
  in_volume deletions sh -c 'cd /data && if [ -f deleted-companies.jsonl ]; then cat deleted-companies.jsonl; fi' > "$work/deleted-companies.jsonl"
fi

step="describing the backup"
data_key="$(api_env App__DataEncryptionKey)" || fail "cannot query docker."
[[ -n $data_key ]] || fail "the api container does not exist, so the encryption key in use is unknown."
version="$(api_env App__Version)"
created="$(date -u +%Y%m%dT%H%M%SZ)"
{
  echo "format 1"
  echo "created $created"
  echo "version ${version:-unknown}"
  echo "data-key-sha256 $(printf '%s' "$data_key" | sha256sum | cut -d ' ' -f 1)"
  sed 's/^/table /' "$work/tables"
} > "$work/manifest"

# --- Encrypt and publish --------------------------------------------------------------------------------------------
step="encrypting the backup"
name="coresuite-$created.tar.age"
partial="$BACKUP_DIR/.partial-$created"
tar -C "$work" -cf - manifest document-keys db.dump storage.tar keys.tar deleted-companies.jsonl | age -R "$recipient" > "$partial"
sync
(cd "$BACKUP_DIR" && sha256sum < ".partial-$created" | cut -d ' ' -f 1 > "$name.sha256")
# The final name appears only now: a listing never shows an unfinished backup.
mv "$partial" "$BACKUP_DIR/$name"
partial=""
echo "ok $created" > "$BACKUP_DIR/last-result"
echo "backup: $name is complete ($(wc -l < "$work/document-keys") documents, $(($(wc -c < "$BACKUP_DIR/$name") / 1024)) KB)."

# Timestamps in the names sort by age. Only names this script makes are ever removed. By age as well as by number:
# several deploys in a week must not push out nightly backups the operator's computer has not fetched yet.
step="removing old backups"
mapfile -t all < <(cd "$BACKUP_DIR" && ls -1 | grep -E '^coresuite-[0-9]{8}T[0-9]{6}Z\.tar\.age$' | LC_ALL=C sort -r)
cutoff="coresuite-$(date -u -d "$KEEP_DAYS days ago" +%Y%m%dT%H%M%SZ).tar.age"
for old in "${all[@]:KEEP}"; do
  [[ $old < $cutoff ]] || continue
  rm -f "$BACKUP_DIR/$old" "$BACKUP_DIR/$old.sha256"
done

# The copy on the operator's computer is the one that survives the loss of this server.
step="checking the last fetch"
marker="$BACKUP_DIR/last-fetched"
[[ -f $marker ]] || marker="$recipient"
if [[ -z $mode && -n "$(find "$marker" -mtime "+$((FETCH_LIMIT_DAYS - 1))")" ]]; then
  echo "backup: no backup has been fetched for $FETCH_LIMIT_DAYS days." >&2
  notify "CoreSuite backups are not being fetched" "The backups on the server are fine, but none has been copied to your computer for $FETCH_LIMIT_DAYS days. Check the scheduled task on your computer (deploy/README.md, Backups)."
fi
