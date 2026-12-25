#!/usr/bin/env bash
# Restore a coordinated backup. Creates a fresh pre-restore backup first.
set -Eeuo pipefail
APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
cd "$APP_DIR"
fail(){ printf '[LetterVault Restore] ERROR: %s\n' "$*" >&2; exit 1; }
command -v docker >/dev/null 2>&1 || fail "Docker is required."
command -v flock >/dev/null 2>&1 || fail "flock is required."
command -v curl >/dev/null 2>&1 || fail "curl is required for the post-restore health check."
[[ -f .env && -f docker-compose.yml ]] || fail "Run from an installed LetterVault checkout with .env."
docker compose version >/dev/null 2>&1 || fail "Docker Compose v2 is required."
BACKUP_DIR="${1:-}"
[[ -n "$BACKUP_DIR" && -d "$BACKUP_DIR" ]] || fail "Usage: sudo bash restore.sh /var/backups/lettervault/<timestamp>"
BACKUP_DIR="$(cd -- "$BACKUP_DIR" && pwd -P)"
for file in postgres.dump letters.tar.gz branding.tar.gz manifest.txt env.backup SHA256SUMS; do
  [[ -s "$BACKUP_DIR/$file" ]] || fail "Backup is missing $file."
done
(cd "$BACKUP_DIR" && sha256sum -c SHA256SUMS) || fail "Backup checksum verification failed."
cmp -s .env "$BACKUP_DIR/env.backup" || fail "The current .env differs from the backup. Review env.backup and restore the matching protected configuration before restoring database/files."
exec 9>"$APP_DIR/.git/lettervault-restore.lock"
flock -n 9 || fail "Another LetterVault restore is running."
COMPOSE_PROJECT_NAME="${COMPOSE_PROJECT_NAME:-$(sed -n 's/^COMPOSE_PROJECT_NAME=//p' .env | tail -n1)}"
PROJECT_NAME="${COMPOSE_PROJECT_NAME:-$(basename "$APP_DIR" | tr '[:upper:]' '[:lower:]')}"
cat <<'WARNING'
This operation replaces the current LetterVault database, correspondence files and branding
with the selected backup. A pre-restore backup will be created first. The app remains stopped
if any restore step fails so that incomplete data is not served.
WARNING
read -r -p 'Type RESTORE LETTERVAULT BACKUP to continue: ' CONFIRM
[[ "$CONFIRM" == "RESTORE LETTERVAULT BACKUP" ]] || { echo "Restore cancelled."; exit 0; }

bash ./backup.sh
APP_WAS_RUNNING=0
if docker compose ps --status running --services | grep -qx lettervault; then APP_WAS_RUNNING=1; fi
docker compose stop lettervault >/dev/null || true
RESTORE_OK=0
restart_after_restore(){
  if [[ "$RESTORE_OK" == 1 && "$APP_WAS_RUNNING" == 1 ]]; then docker compose start lettervault >/dev/null || true; fi
}
trap restart_after_restore EXIT

docker compose ps --status running --services | grep -qx postgres || fail "PostgreSQL must be running."
echo "[LetterVault Restore] Restoring PostgreSQL database..."
docker compose exec -T postgres pg_restore --exit-on-error -U postgres -d lettervault --clean --if-exists --no-owner --role=lettervault_app < "$BACKUP_DIR/postgres.dump"

echo "[LetterVault Restore] Restoring correspondence files..."
docker run --rm --network none \
  -v "${PROJECT_NAME}_lettervault_files:/target" \
  -v "$BACKUP_DIR:/backup:ro" busybox:1.37.0 sh -ec \
  'find /target -mindepth 1 -maxdepth 1 -exec rm -rf -- {} +; tar -xzf /backup/letters.tar.gz -C /target; chown -R 1654:1654 /target'

echo "[LetterVault Restore] Restoring branding files..."
docker run --rm --network none \
  -v "${PROJECT_NAME}_lettervault_branding:/target" \
  -v "$BACKUP_DIR:/backup:ro" busybox:1.37.0 sh -ec \
  'find /target -mindepth 1 -maxdepth 1 -exec rm -rf -- {} +; tar -xzf /backup/branding.tar.gz -C /target; chown -R 1654:1654 /target'

if [[ "$APP_WAS_RUNNING" == 1 ]]; then
  docker compose start lettervault >/dev/null
  PORT="$(sed -n 's/^LETTERVAULT_PORT=//p' .env | tail -n1)"
  PORT="${PORT:-3000}"
  READY=0
  for attempt in $(seq 1 90); do
    STATUS="$(curl --silent --output /dev/null --write-out '%{http_code}' --max-time 5 "http://127.0.0.1:$PORT/Account/Login" || true)"
    if [[ "$STATUS" == 200 || "$STATUS" == 302 ]]; then READY=1; break; fi
    sleep 2
  done
  [[ "$READY" == 1 ]] || { docker compose stop lettervault >/dev/null || true; fail "Restored app did not pass health check. App remains stopped; pre-restore backup is available."; }
fi
RESTORE_OK=1
echo "[LetterVault Restore] Restore completed. Retain the pre-restore backup until business validation is complete."
