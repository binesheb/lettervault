#!/usr/bin/env bash
# Safe in-place LetterVault update. Preserves .env and all named Docker volumes.
# Never use docker compose down -v here: it deletes the database and uploaded files.
set -Eeuo pipefail

APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
cd "$APP_DIR"

info(){ printf '[LetterVault Update] %s\n' "$*"; }
fail(){ printf '[LetterVault Update] ERROR: %s\n' "$*" >&2; exit 1; }

EXPECTED_COMMIT=""
if (( $# > 0 )); then
  [[ $# -eq 2 && "$1" == "--expect-commit" && "$2" =~ ^[[:xdigit:]]{40}$ ]] || fail "Usage: sudo bash update.sh [--expect-commit <40-character Git SHA>]"
  EXPECTED_COMMIT="${2,,}"
fi

command -v git >/dev/null 2>&1 || fail "git is required."
command -v docker >/dev/null 2>&1 || fail "Docker is required."
command -v curl >/dev/null 2>&1 || fail "curl is required for the post-update health check."
command -v flock >/dev/null 2>&1 || fail "flock (util-linux) is required to serialize updates."
[[ -d .git ]] || fail "The Git metadata directory is required for the update lock."
exec 9>"$APP_DIR/.git/lettervault-update.lock"
flock -n 9 || fail "Another LetterVault update is already running."
docker compose version >/dev/null 2>&1 || fail "Docker Compose plugin is required."
[[ -f .env ]] || fail "No .env found. Run install.sh for the initial installation."
[[ -f docker-compose.yml ]] || fail "Run this script from the LetterVault repository directory."

QUESTPDF_LICENSE="$(sed -n 's/^LETTERVAULT_QUESTPDF_LICENSE=//p' .env | tail -n1)"
case "$QUESTPDF_LICENSE" in
  Community|Professional|Enterprise) ;;
  *) fail "Set LETTERVAULT_QUESTPDF_LICENSE=Community, Professional or Enterprise in .env after confirming the legal entity's eligibility. No source update or container change has been made." ;;
esac

BRANCH="$(git branch --show-current)"
[[ "$BRANCH" == "main" ]] || fail "Updates are supported from main only (current branch: $BRANCH). Switch to main after preserving any local work."
if [[ -n "$(git status --porcelain)" ]]; then
  fail "Local checkout changes detected. Commit or safely preserve them before updating; the updater will not overwrite local source changes."
fi

# Check the actual mounted deployment before any backup, checkout change or
# container operation. Legacy SQL Server and ambiguous storage must fail closed.
[[ -f scripts/check-deployment.sh ]] || fail "Deployment inventory check is missing."
info "Checking the deployed database and persistent storage..."
bash scripts/check-deployment.sh || fail "Deployment inventory check failed. No backup or container change was attempted."

info "Fetching the target commit from origin/main..."
git fetch origin refs/heads/main || fail "Could not fetch origin/main. No backup or container change was attempted."
TARGET_COMMIT="$(git rev-parse --verify 'FETCH_HEAD^{commit}')" || fail "Could not resolve the fetched commit."
if [[ -n "$EXPECTED_COMMIT" && "$TARGET_COMMIT" != "$EXPECTED_COMMIT" ]]; then
  fail "Expected $EXPECTED_COMMIT, but origin/main is $TARGET_COMMIT. No backup or container change was attempted."
fi
git merge-base --is-ancestor HEAD "$TARGET_COMMIT" || fail "Local main cannot fast-forward to $TARGET_COMMIT. No backup or container change was attempted."

[[ -f backup.sh ]] || fail "backup.sh is missing. Pull the current main branch before updating."
info "Creating a coordinated pre-update backup of PostgreSQL, correspondence files and branding..."
bash ./backup.sh || fail "Pre-update backup failed. No source update or container recreation was attempted."

info "Fast-forwarding to the checked commit $TARGET_COMMIT..."
git merge --ff-only "$TARGET_COMMIT"
[[ "$(git rev-parse HEAD)" == "$TARGET_COMMIT" ]] || fail "Local main did not land on the checked commit; stopping before container recreation."

# Preserve the operator's existing bind address and HTTP opt-in. Updates never widen
# network exposure or change the deployment security mode automatically.
chmod 600 .env

info "Validating Compose configuration..."
docker compose config -q
PORT="$(sed -n 's/^LETTERVAULT_PORT=//p' .env | tail -n1)"
PORT="${PORT:-3000}"
[[ "$PORT" =~ ^[0-9]+$ ]] && (( PORT >= 1 && PORT <= 65535 )) || fail "Invalid LETTERVAULT_PORT in .env."

info "Building the updated application image..."
docker compose build lettervault
info "Preparing persistent application volumes for the non-root container user..."
docker compose stop lettervault >/dev/null 2>&1 || true
docker compose run --rm --no-deps --cap-add CHOWN --user 0 --entrypoint /bin/sh lettervault -ec 'mkdir -p /app/App_Data/letters /app/App_Data/branding && chown -R "${APP_UID:-1654}:${APP_UID:-1654}" /app/App_Data/letters /app/App_Data/branding'
info "Recreating only the LetterVault application container; dependencies and named volumes are left untouched..."
docker compose up -d --no-deps lettervault

PUBLISHED="$(docker compose port lettervault 8080)" || fail "Could not determine the published application endpoint."
PUBLISHED_HOST="${PUBLISHED%:*}"
PUBLISHED_PORT="${PUBLISHED##*:}"
case "$PUBLISHED_HOST" in
  0.0.0.0|::|\[::\]) PUBLISHED_HOST="127.0.0.1" ;;
  # Compose may already bracket an IPv6 address for use in a URL.
  \[*\]) ;;
  *:*) PUBLISHED_HOST="[$PUBLISHED_HOST]" ;;
esac
[[ "$PUBLISHED_PORT" =~ ^[0-9]+$ ]] || fail "Docker Compose returned an invalid published endpoint: $PUBLISHED"
HEALTH_URL="http://$PUBLISHED_HOST:$PUBLISHED_PORT/Account/Login"

info "Waiting for LetterVault HTTP endpoint at $HEALTH_URL..."
READY=0
for attempt in $(seq 1 90); do
  STATUS="$(curl --silent --output /dev/null --write-out '%{http_code}' --max-time 5 "$HEALTH_URL" || true)"
  if [[ "$STATUS" == "200" || "$STATUS" == "302" ]]; then READY=1; break; fi
  if ! docker compose ps --status running --services | grep -qx lettervault; then
    docker compose logs --tail=100 lettervault postgres || true
    fail "LetterVault container stopped during update. Persistent volumes were not removed."
  fi
  sleep 2
done
[[ "$READY" -eq 1 ]] || {
  docker compose logs --tail=100 lettervault postgres || true
  fail "Health check timed out. Persistent volumes were not removed."
}

info "Update completed and HTTP endpoint responded with $STATUS."
info "Published endpoint: $PUBLISHED"
BIND_ADDRESS="$(sed -n 's/^LETTERVAULT_BIND_ADDRESS=//p' .env | tail -n1)"
BIND_ADDRESS="${BIND_ADDRESS:-127.0.0.1}"
if [[ "$BIND_ADDRESS" == "0.0.0.0" || "$BIND_ADDRESS" == "::" ]]; then
  info "LAN URL: http://<SERVER-LAN-IP>:$PUBLISHED_PORT (replace with this server's LAN IP)."
else
  info "Published host binding: $BIND_ADDRESS:$PUBLISHED_PORT"
fi
info "No database, PDF, branding, or other named Docker volume was deleted."
info "If trusted-LAN HTTP is enabled, firewall this port to trusted LAN clients only; use Nginx HTTPS before broader access."
