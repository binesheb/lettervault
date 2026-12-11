#!/usr/bin/env bash
# Safe, serialized deployment of the tested main-branch revision.
set -Eeuo pipefail

APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
TARGET_SHA="${1:-}"
[[ "$TARGET_SHA" =~ ^[0-9a-f]{40}$ ]] || { echo "Usage: $0 <40-character-commit-sha>" >&2; exit 2; }
cd "$APP_DIR"

exec 9>/tmp/lettervault-deploy.lock
flock -n 9 || { echo "Another LetterVault deployment is already running." >&2; exit 1; }

command -v docker >/dev/null 2>&1 || { echo "Docker is required." >&2; exit 1; }
command -v flock >/dev/null 2>&1 || { echo "flock (util-linux) is required." >&2; exit 1; }
command -v git >/dev/null 2>&1 || { echo "Git is required." >&2; exit 1; }
command -v curl >/dev/null 2>&1 || { echo "curl is required." >&2; exit 1; }
docker compose version >/dev/null 2>&1 || { echo "Docker Compose plugin is required." >&2; exit 1; }
[[ -f .env ]] || { echo "Missing $APP_DIR/.env. Run install.sh once before enabling auto-deployment." >&2; exit 1; }
git diff --quiet && git diff --cached --quiet || { echo "Tracked local changes detected. Refusing to overwrite them." >&2; exit 1; }
[[ -z "$(git ls-files --others --exclude-standard)" ]] || { echo "Untracked files detected. Clean the deployment directory before deploying." >&2; exit 1; }

echo "[LetterVault] Fetching the requested GitHub revision..."
git fetch --prune origin main
REMOTE_SHA="$(git rev-parse FETCH_HEAD)"
[[ "$TARGET_SHA" == "$REMOTE_SHA" ]] || { echo "Requested revision is not the current origin/main. Refusing deployment." >&2; exit 1; }
PREVIOUS_SHA="$(git rev-parse HEAD)"
PREVIOUS_IMAGE_ID="$(docker inspect --format='{{.Image}}' lettervault 2>/dev/null || true)"
if [[ "$PREVIOUS_SHA" == "$TARGET_SHA" ]]; then
  echo "[LetterVault] This revision is already deployed."
  exit 0
fi

rollback() {
  local rc=$?
  trap - ERR
  set +e
  echo "[LetterVault] Deployment failed. Rolling application code back to $PREVIOUS_SHA..."
  git reset --hard "$PREVIOUS_SHA"
  export LETTERVAULT_IMAGE_TAG="$PREVIOUS_SHA"
  if [[ -n "$PREVIOUS_IMAGE_ID" ]]; then
    docker tag "$PREVIOUS_IMAGE_ID" "ghcr.io/binesheb/lettervault:$PREVIOUS_SHA"
    docker compose up -d --no-deps --no-build lettervault
  else
    docker compose build lettervault
    docker compose up -d --no-deps lettervault
  fi
  echo "[LetterVault] Rollback attempted. Check: docker compose logs --tail=100 lettervault"
  exit "$rc"
}
trap rollback ERR

echo "[LetterVault] Updating application source..."
git reset --hard "$TARGET_SHA"
export LETTERVAULT_IMAGE_TAG="$TARGET_SHA"
docker compose config -q

echo "[LetterVault] Pulling the tested image from GitHub Container Registry..."
docker compose pull lettervault
echo "[LetterVault] Replacing only the web application container (SQL/data volumes are retained)..."
docker compose up -d --no-deps --no-build lettervault

PORT="$(sed -n 's/^LETTERVAULT_PORT=//p' .env | tail -n1)"
PORT="${PORT:-3000}"
[[ "$PORT" =~ ^[0-9]+$ ]] && (( PORT >= 1 && PORT <= 65535 ))

echo "[LetterVault] Waiting for the new version to respond..."
READY=0
for attempt in $(seq 1 90); do
  if curl --silent --fail "http://127.0.0.1:$PORT/Account/Login" >/dev/null 2>&1; then
    READY=1
    break
  fi
  if ! docker compose ps --status running --services | grep -qx lettervault; then
    docker compose logs --tail=100 lettervault
    false
  fi
  sleep 2
done
if [[ "$READY" -ne 1 ]]; then
  docker compose logs --tail=100 lettervault
  echo "Health check timed out after 180 seconds." >&2
  false
fi

trap - ERR
echo "[LetterVault] Deployment successful: $TARGET_SHA"
echo "[LetterVault] SQL Server, database, PDFs and company logo volumes were not removed."
