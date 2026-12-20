#!/usr/bin/env bash
# Coordinated backup of PostgreSQL, correspondence PDFs and branding volumes.
set -Eeuo pipefail
APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
cd "$APP_DIR"
fail(){ printf '[LetterVault Backup] ERROR: %s\n' "$*" >&2; exit 1; }
command -v docker >/dev/null 2>&1 || fail "Docker is required."
command -v flock >/dev/null 2>&1 || fail "flock is required."
[[ -f .env && -f docker-compose.yml ]] || fail "Run from an installed LetterVault checkout with .env."
docker compose version >/dev/null 2>&1 || fail "Docker Compose v2 is required."
exec 9>"$APP_DIR/.git/lettervault-backup.lock"
flock -n 9 || fail "Another LetterVault backup is running."
COMPOSE_PROJECT_NAME="${COMPOSE_PROJECT_NAME:-$(sed -n 's/^COMPOSE_PROJECT_NAME=//p' .env | tail -n1)}"
PROJECT_NAME="${COMPOSE_PROJECT_NAME:-$(basename "$APP_DIR" | tr '[:upper:]' '[:lower:]')}"
BACKUP_ROOT="${LETTERVAULT_BACKUP_DIR:-/var/backups/lettervault}"
STAMP="$(date -u +%Y%m%dT%H%M%SZ)-$(date +%s%N)"
BACKUP_DIR="$BACKUP_ROOT/$STAMP"
umask 077
mkdir -p "$BACKUP_DIR"
chmod 700 "$BACKUP_ROOT" "$BACKUP_DIR"
APP_WAS_RUNNING=0
if docker compose ps --status running --services | grep -qx lettervault; then APP_WAS_RUNNING=1; fi
RESTART_APP=0
restore_app(){ if [[ "$RESTART_APP" == 1 && "$APP_WAS_RUNNING" == 1 ]]; then docker compose start lettervault >/dev/null || true; fi; }
cleanup(){
  if [[ ! -s "$BACKUP_DIR/SHA256SUMS" ]]; then rm -rf -- "$BACKUP_DIR"; fi
  restore_app
}
trap cleanup EXIT

docker compose ps --status running --services | grep -qx postgres || fail "PostgreSQL must be running before backup."
if [[ "$APP_WAS_RUNNING" == 1 ]]; then
  docker compose stop lettervault >/dev/null
  RESTART_APP=1
fi

printf '[LetterVault Backup] Exporting PostgreSQL...\n'
docker compose exec -T postgres pg_dump -U postgres -d lettervault -Fc > "$BACKUP_DIR/postgres.dump"
[[ -s "$BACKUP_DIR/postgres.dump" ]] || fail "PostgreSQL dump is empty."

printf '[LetterVault Backup] Archiving persistent correspondence and branding volumes...\n'
docker run --rm --network none \
  --env BACKUP_UID="$(id -u)" --env BACKUP_GID="$(id -g)" \
  -v "${PROJECT_NAME}_lettervault_files:/source:ro" \
  -v "$BACKUP_DIR:/backup" busybox:1.37.0 sh -ec \
  'tar -czf /backup/letters.tar.gz -C /source .; chown "$BACKUP_UID:$BACKUP_GID" /backup/letters.tar.gz'
docker run --rm --network none \
  --env BACKUP_UID="$(id -u)" --env BACKUP_GID="$(id -g)" \
  -v "${PROJECT_NAME}_lettervault_branding:/source:ro" \
  -v "$BACKUP_DIR:/backup" busybox:1.37.0 sh -ec \
  'tar -czf /backup/branding.tar.gz -C /source .; chown "$BACKUP_UID:$BACKUP_GID" /backup/branding.tar.gz'
cat > "$BACKUP_DIR/manifest.txt" <<EOF
LetterVault coordinated backup
Created UTC: $STAMP
Repository commit: $(git rev-parse HEAD 2>/dev/null || echo unknown)
Compose project: $PROJECT_NAME
Database: lettervault (PostgreSQL custom format)
Volumes: ${PROJECT_NAME}_lettervault_files, ${PROJECT_NAME}_lettervault_branding
EOF
cp .env "$BACKUP_DIR/env.backup"
chmod 600 "$BACKUP_DIR/env.backup"
(cd "$BACKUP_DIR" && sha256sum postgres.dump letters.tar.gz branding.tar.gz manifest.txt env.backup > SHA256SUMS)
chmod 600 "$BACKUP_DIR"/*
printf '[LetterVault Backup] Backup completed: %s\n' "$BACKUP_DIR"
printf '[LetterVault Backup] Protect and copy this directory to encrypted off-host storage. It contains confidential correspondence.\n'
