#!/usr/bin/env bash
# Safe in-place LetterVault update. Preserves .env and all named Docker volumes.
# Never use docker compose down -v here: it deletes the database and uploaded files.
set -Eeuo pipefail

APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
cd "$APP_DIR"

info(){ printf '[LetterVault Update] %s\n' "$*"; }
fail(){ printf '[LetterVault Update] ERROR: %s\n' "$*" >&2; exit 1; }

command -v git >/dev/null 2>&1 || fail "git is required."
command -v docker >/dev/null 2>&1 || fail "Docker is required."
docker compose version >/dev/null 2>&1 || fail "Docker Compose plugin is required."
[[ -f .env ]] || fail "No .env found. Run install.sh for the initial installation."
[[ -f docker-compose.yml ]] || fail "Run this script from the LetterVault repository directory."

BRANCH="$(git branch --show-current)"
[[ "$BRANCH" == "main" ]] || fail "Updates are supported from main only (current branch: $BRANCH). Switch to main after preserving any local work."
if [[ -n "$(git status --porcelain --untracked-files=no)" ]]; then
  fail "Tracked local changes detected. Commit or safely preserve them before updating; the updater will not overwrite local source changes."
fi

info "Fetching and fast-forwarding the main branch..."
git fetch origin main
git pull --ff-only origin main

# Upgrade old installations from the former loopback-only default. Preserve any
# deliberately configured private interface address.
if grep -q '^LETTERVAULT_BIND_ADDRESS=127\.0\.0\.1$' .env; then
  sed -i 's/^LETTERVAULT_BIND_ADDRESS=.*/LETTERVAULT_BIND_ADDRESS=0.0.0.0/' .env
  info "Updated the old loopback-only binding to 0.0.0.0 for direct IP:port access."
elif ! grep -q '^LETTERVAULT_BIND_ADDRESS=' .env; then
  printf '\nLETTERVAULT_BIND_ADDRESS=0.0.0.0\n' >> .env
  info "Added the direct-access bind address."
fi
chmod 600 .env

info "Validating Compose configuration..."
docker compose config -q
PORT="$(sed -n 's/^LETTERVAULT_PORT=//p' .env | tail -n1)"
PORT="${PORT:-3000}"
[[ "$PORT" =~ ^[0-9]+$ ]] || fail "Invalid LETTERVAULT_PORT in .env."

info "Building the updated application image..."
docker compose build lettervault
info "Recreating services without removing persistent volumes..."
docker compose up -d --remove-orphans

info "Waiting for LetterVault HTTP endpoint..."
READY=0
for attempt in $(seq 1 90); do
  STATUS="$(curl --silent --output /dev/null --write-out '%{http_code}' --max-time 5 "http://127.0.0.1:$PORT/Account/Login" || true)"
  if [[ "$STATUS" == "200" || "$STATUS" == "302" ]]; then READY=1; break; fi
  if ! docker compose ps --status running --services | grep -qx lettervault; then
    docker compose logs --tail=100 lettervault sqlserver || true
    fail "LetterVault container stopped during update. Persistent volumes were not removed."
  fi
  sleep 2
done
[[ "$READY" -eq 1 ]] || {
  docker compose logs --tail=100 lettervault sqlserver || true
  fail "Health check timed out. Persistent volumes were not removed."
}

PUBLISHED="$(docker compose port lettervault 8080)"
info "Update completed and HTTP endpoint responded with $STATUS."
info "Published endpoint: $PUBLISHED"
info "Open http://<SERVER-IP>:$PORT from a network permitted by your firewall."
info "No database, PDF, branding, or other named Docker volume was deleted."
info "HTTP is unencrypted; configure HTTPS and restrict the port before staff/public use."
