#!/usr/bin/env bash
# One-time provisioning of the CoreSuite VPS (Debian or Ubuntu). Safe to re-run.
#
# Run as root on the server, passing the user the CI deploy job logs in as:
#   scp deploy/bootstrap-vps.sh root@<host>:/root/ && ssh root@<host> 'bash /root/bootstrap-vps.sh <deploy-user>'
#
# Why this is not done by the CI pipeline: installing packages needs root, and the
# deploy key should only be able to pull images and restart containers.
set -euo pipefail

DEPLOY_USER="${1:?usage: bootstrap-vps.sh <deploy-user>}"
[[ "$(id -u)" -eq 0 ]] || { echo "Run as root." >&2; exit 1; }
id "$DEPLOY_USER" >/dev/null 2>&1 || { echo "User '$DEPLOY_USER' does not exist." >&2; exit 1; }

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

# 3. App directory and an .env template that only the deploy user can read.
APP_DIR="$(getent passwd "$DEPLOY_USER" | cut -d: -f6)/coresuite"
install -d -o "$DEPLOY_USER" -g "$DEPLOY_USER" -m 700 "$APP_DIR"
if [[ ! -f "$APP_DIR/.env" ]]; then
  cat > "$APP_DIR/.env" <<'ENV'
DOMAIN=example.com
POSTGRES_PASSWORD=change-me
ADMIN_EMAIL=admin@example.com
ADMIN_PASSWORD=change-me
ENV
  chown "$DEPLOY_USER:$DEPLOY_USER" "$APP_DIR/.env"
  chmod 600 "$APP_DIR/.env"
  echo "Created $APP_DIR/.env - edit it now: set DOMAIN and replace every 'change-me'."
  echo "ADMIN_PASSWORD needs 6+ characters with an uppercase letter, a lowercase letter, a digit and a symbol; the API refuses to start otherwise."
fi

# 4. Caddy needs 80 and 443 (443/udp for HTTP/3). Only touch ufw if it is already in use.
if command -v ufw >/dev/null 2>&1 && ufw status | grep -q "Status: active"; then
  ufw allow 80/tcp
  ufw allow 443/tcp
  ufw allow 443/udp
fi

docker --version
docker compose version
echo "Done. Next: edit $APP_DIR/.env, point DNS for DOMAIN at this server, then re-run the deploy job."
