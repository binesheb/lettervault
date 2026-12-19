#!/usr/bin/env bash
# LetterVault destructive clean reinstall.
#
# This script intentionally refuses to run until the repository has been converted
# to PostgreSQL. It removes LetterVault containers, project volumes and local app
# images, deletes the old .env, and then runs the PostgreSQL-aware install.sh.
#
# WARNING: ALL LetterVault database, PDF and branding data will be permanently lost.

set -Eeuo pipefail

APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
cd "$APP_DIR"

RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
NC='\033[0m'
info(){ printf "${GREEN}[LetterVault]${NC} %s\n" "$*"; }
warn(){ printf "${YELLOW}[Warning]${NC} %s\n" "$*" >&2; }
fail(){ printf "${RED}[Error]${NC} %s\n" "$*" >&2; exit 1; }

# The previous SQL Server .env has no PostgreSQL secrets. Supply throwaway
# interpolation values only for Compose inspection/shutdown; these are never
# written to .env or used to start a database.
compose_reset(){
  POSTGRES_ADMIN_PASSWORD="${POSTGRES_ADMIN_PASSWORD:-lettervault-reset-validation-only}" LETTERVAULT_DB_PASSWORD="${LETTERVAULT_DB_PASSWORD:-lettervault-reset-validation-only}" docker compose "$@"
}

[[ -f docker-compose.yml ]] || fail "docker-compose.yml was not found in $APP_DIR."
[[ -f install.sh ]] || fail "install.sh was not found in $APP_DIR."
command -v docker >/dev/null 2>&1 || fail "Docker is required."
docker compose version >/dev/null 2>&1 || fail "Docker Compose v2 is required."
docker info >/dev/null 2>&1 || fail "Docker daemon is unavailable. Run with appropriate privileges."

# Safety gate: never run the old SQL Server installer by mistake.
SERVICES="$(compose_reset config --services)"
grep -qx 'postgres' <<<"$SERVICES" || fail "This checkout is not PostgreSQL-ready yet (Compose service 'postgres' is missing). Update the repository before running this reset."
if grep -qx 'sqlserver' <<<"$SERVICES"; then
  fail "SQL Server service is still configured. Refusing to erase anything."
fi
VOLUMES="$(compose_reset config --volumes)"
grep -qx 'postgres_data' <<<"$VOLUMES" || fail "Expected persistent PostgreSQL volume 'postgres_data' is missing. Review Compose before continuing."

cat <<'WARNING'

======================================================================
                 DESTRUCTIVE LETTERVAULT RESET
======================================================================
This will permanently delete:
  - LetterVault PostgreSQL database and all records
  - All uploaded correspondence/PDF files
  - All branding/logo assets
  - LetterVault containers, project network and local app image
  - Existing LetterVault .env credentials and setup token

The Git working tree and source files will NOT be deleted.
No other Docker project or volume will intentionally be removed.
======================================================================

WARNING

read -r -p 'Type ERASE LETTERVAULT DATA to continue: ' CONFIRM
[[ "$CONFIRM" == "ERASE LETTERVAULT DATA" ]] || {
  info "Reset cancelled. Nothing was changed."
  exit 0
}

info "Stopping and removing the current LetterVault Compose project..."
compose_reset down --volumes --rmi local --remove-orphans

# Remove the exact legacy SQL Server resources created by the previous
# Compose project. These names are intentionally explicit; do not wildcard
# Docker volumes or prune unrelated resources.
if docker container inspect lettervault-sql >/dev/null 2>&1; then
  docker rm -f lettervault-sql
fi

for volume in \
  lettervault_lettervault_sql \
  lettervault_lettervault_files \
  lettervault_lettervault_branding; do
  if docker volume inspect "$volume" >/dev/null 2>&1; then
    info "Removing legacy LetterVault volume: $volume"
    docker volume rm "$volume"
  fi
done

if [[ -f .env ]]; then
  rm -f -- .env
  info "Removed old LetterVault .env configuration."
fi

info "Verifying that legacy LetterVault containers and volumes are gone..."
if docker container inspect lettervault >/dev/null 2>&1; then
  fail "Container 'lettervault' still exists. Inspect it manually; installer was not started."
fi
if docker container inspect lettervault-sql >/dev/null 2>&1; then
  fail "Legacy SQL Server container still exists. Installer was not started."
fi
if docker container inspect lettervault-postgres >/dev/null 2>&1; then
  fail "PostgreSQL container still exists. Installer was not started."
fi
for volume in lettervault_postgres_data lettervault_lettervault_sql lettervault_lettervault_files lettervault_lettervault_branding; do
  if docker volume inspect "$volume" >/dev/null 2>&1; then
    fail "Legacy volume $volume still exists. Installer was not started."
  fi
done

info "Starting the PostgreSQL-aware installer..."
exec bash ./install.sh
