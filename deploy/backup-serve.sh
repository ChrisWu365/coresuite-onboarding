#!/usr/bin/env bash
# The only thing the operator's backup key can do on the server (Slice 36, AC-36.4): list the backups, send one, and note
# that it arrived. deploy/bootstrap-vps.sh installs it as the forced command of that SSH key, so whatever the client
# asks for arrives here as text in SSH_ORIGINAL_COMMAND and is compared, never executed. The backups are encrypted.
set -euo pipefail

BACKUP_DIR="${BACKUP_DIR:-$HOME/coresuite-backup}"
NAME='coresuite-[0-9]{8}T[0-9]{6}Z\.tar\.age'
request="${SSH_ORIGINAL_COMMAND:-}"
cd "$BACKUP_DIR"

if [[ $request == list ]]; then
  # "<name> <bytes> <sha256>" per complete backup.
  for file in coresuite-*.tar.age; do
    [[ $file =~ ^$NAME$ && -f $file.sha256 ]] || continue
    echo "$file $(wc -c < "$file") $(cat "$file.sha256")"
  done
elif [[ $request =~ ^get\ ($NAME)$ && -f ${BASH_REMATCH[1]} ]]; then
  cat "${BASH_REMATCH[1]}"
elif [[ $request =~ ^fetched\ ($NAME)$ && -f ${BASH_REMATCH[1]} ]]; then
  touch last-fetched
else
  echo "backup-serve: only 'list', 'get <backup>' and 'fetched <backup>' are allowed." >&2
  exit 2
fi
