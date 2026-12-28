#!/usr/bin/env bash
# One-time provisioning of the CoreSuite VPS (Debian or Ubuntu). Safe to re-run.
#
# Run as root on the server, passing the user the CI deploy job logs in as:
#   scp deploy/bootstrap-vps.sh root@<host>:/root/ && ssh root@<host> 'bash /root/bootstrap-vps.sh <deploy-user>'
#
# Why this is not done by the CI pipeline: installing packages needs root, and the
# deploy key should only be able to pull images and restart containers.
#
# Backups (Slice 36; deploy/README.md, "Backups") need two public keys, given once:
#   bash /root/bootstrap-vps.sh <deploy-user> <age public key> <file with the SSH public key that fetches backups>
# A fourth, optional argument is the file with the SSH public key of the outside check (Slice 50), which can only list the
# backups. It can be added later, with the two others left empty: bootstrap-vps.sh <deploy-user> '' '' <file>
# Without them the stored ones stay. Until they are given, a deploy over existing data is refused.
set -euo pipefail

DEPLOY_USER="${1:?usage: bootstrap-vps.sh <deploy-user> [<age public key> <ssh public key file>] [<list key file>]}"
BACKUP_RECIPIENT="${2:-}"
FETCH_KEY_FILE="${3:-}"
LIST_KEY_FILE="${4:-}"
[[ "$(id -u)" -eq 0 ]] || { echo "Run as root." >&2; exit 1; }
id "$DEPLOY_USER" >/dev/null 2>&1 || { echo "User '$DEPLOY_USER' does not exist." >&2; exit 1; }

# Both or neither, and the public half only: the private age key must never reach this server.
if [[ -n "$BACKUP_RECIPIENT$FETCH_KEY_FILE" ]]; then
  # Classic keys only: the age package of the server's distribution may be too old for post-quantum ones.
  [[ "$BACKUP_RECIPIENT" != age1pq1* ]] || { echo "The second argument is a post-quantum age key (age1pq1...), which is not supported. Make a classic one: age-keygen -pq=false -o <file>" >&2; exit 1; }
  [[ "$BACKUP_RECIPIENT" =~ ^age1[0-9a-z]{58}$ ]] || { echo "The second argument must be a classic age public key (age1..., 62 characters)." >&2; exit 1; }
  FETCH_KEY="$(cut -d ' ' -f 1,2 "$FETCH_KEY_FILE")"
  [[ "$FETCH_KEY" =~ ^ssh-ed25519\ [A-Za-z0-9+/=]+$ ]] || { echo "The third argument must be a file with one ssh-ed25519 public key." >&2; exit 1; }
fi

if [[ -n "$LIST_KEY_FILE" ]]; then
  LIST_KEY="$(cut -d ' ' -f 1,2 "$LIST_KEY_FILE")"
  [[ "$LIST_KEY" =~ ^ssh-ed25519\ [A-Za-z0-9+/=]+$ ]] || { echo "The fourth argument must be a file with one ssh-ed25519 public key." >&2; exit 1; }
  [[ "$LIST_KEY" != "${FETCH_KEY:-}" ]] || { echo "The third and fourth arguments must be two different keys." >&2; exit 1; }
fi

# 1. Docker Engine + compose plugin from Docker's official apt repository.
if ! docker compose version >/dev/null 2>&1; then
  . /etc/os-release
  apt-get update
  apt-get install -y ca-certificates curl
  install -m 0755 -d /etc/apt/keyrings
  curl --proto '=https' --tlsv1.2 -fsSL "https://download.docker.com/linux/${ID}/gpg" -o /etc/apt/keyrings/docker.asc
  chmod a+r /etc/apt/keyrings/docker.asc
  echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/${ID} ${VERSION_CODENAME} stable" \
    > /etc/apt/sources.list.d/docker.list
  apt-get update
  apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
fi
systemctl enable --now docker

# 2. Let the deploy user run docker without sudo (takes effect on its next login).
usermod -aG docker "$DEPLOY_USER"

# 3. App directory that only the deploy user can read. The deploy job writes its .env from the GitHub
#    'production' environment on every deploy (deploy/apply-env.sh, deploy/README.md); never edit it by hand.
USER_HOME="$(getent passwd "$DEPLOY_USER" | cut -d: -f6)"
APP_DIR="$USER_HOME/coresuite"
install -d -o "$DEPLOY_USER" -g "$DEPLOY_USER" -m 700 "$APP_DIR"

# 4. Caddy needs 80 and 443 (443/udp for HTTP/3). Only touch ufw if it is already in use.
if command -v ufw >/dev/null 2>&1 && ufw status | grep -q "Status: active"; then
  ufw allow 80/tcp
  ufw allow 443/tcp
  ufw allow 443/udp
fi

# 5. Backups: age encrypts them, tzdata gives the timer New Zealand time. The scripts themselves come with each deploy.
apt-get update
apt-get install -y age curl tzdata util-linux
BACKUP_DIR="$USER_HOME/coresuite-backup"
install -d -o "$DEPLOY_USER" -g "$DEPLOY_USER" -m 700 "$BACKUP_DIR"
if [[ -n "$BACKUP_RECIPIENT" ]]; then
  # As the deploy user, so root never writes through a path that user controls. The old fetch key is replaced. The key
  # can run backup-serve.sh and nothing else: no shell, no forwarding.
  runuser -u "$DEPLOY_USER" -- bash -s -- "$USER_HOME" "$BACKUP_RECIPIENT" "$FETCH_KEY" <<'AS_USER'
set -euo pipefail
umask 077
mkdir -p "$1/.ssh"
keys="$1/.ssh/authorized_keys"
touch "$keys"
if grep ' coresuite-backup-list$' "$keys" | grep -qF -- "$3"; then
  echo "The third argument is the key of the outside check, which can only list. Give the key that fetches backups." >&2
  exit 1
fi
echo "$2" > "$1/coresuite-backup/recipient.txt"
{
  grep -v ' coresuite-backup-fetch$' "$keys" || true
  echo "restrict,command=\"bash $1/coresuite/backup-serve.sh\" $3 coresuite-backup-fetch"
} > "$keys.new"
mv "$keys.new" "$keys"
AS_USER
fi
if [[ -n "$LIST_KEY_FILE" ]]; then
  # The key of the outside check, which GitHub holds (Slice 50). Whatever it asks for, it gets the list: the request is
  # replaced here and not in backup-serve.sh, so a rollback to an older script cannot give it more.
  runuser -u "$DEPLOY_USER" -- bash -s -- "$USER_HOME" "$LIST_KEY" <<'AS_USER'
set -euo pipefail
umask 077
mkdir -p "$1/.ssh"
keys="$1/.ssh/authorized_keys"
touch "$keys"
others="$(grep -v ' coresuite-backup-list$' "$keys" || true)"
# sshd uses the first line that matches a key, so a key listed twice would keep its other, wider rights.
if grep -qF -- "$2" <<< "$others"; then
  echo "The fourth argument is a key that already has another use on this server. Make a new one." >&2
  exit 1
fi
{
  [[ -z $others ]] || printf '%s\n' "$others"
  echo "restrict,command=\"SSH_ORIGINAL_COMMAND=list bash $1/coresuite/backup-serve.sh\" $2 coresuite-backup-list"
} > "$keys.new"
mv "$keys.new" "$keys"
AS_USER
fi

cat > /etc/systemd/system/coresuite-backup.service <<UNIT
[Unit]
Description=CoreSuite backup
After=docker.service network-online.target
Wants=network-online.target

[Service]
Type=oneshot
User=$DEPLOY_USER
ExecStart=/bin/bash $APP_DIR/backup.sh
TimeoutStartSec=2h
Nice=10
IOSchedulingClass=idle
UNIT
cat > /etc/systemd/system/coresuite-backup.timer <<'UNIT'
[Unit]
Description=CoreSuite backup every night, New Zealand time

[Timer]
OnCalendar=*-*-* 02:30:00 Pacific/Auckland
Persistent=true

[Install]
WantedBy=timers.target
UNIT
systemctl daemon-reload
systemctl enable --now coresuite-backup.timer

docker --version
docker compose version
[[ -f "$BACKUP_DIR/recipient.txt" ]] || echo "WARNING: backups are not set up yet. Run this again with the two public keys (deploy/README.md, 'Backups')." >&2
echo "Done. Next: set the secrets of the GitHub 'production' environment (deploy/README.md), point DNS for DOMAIN at this server, then re-run the deploy job."
