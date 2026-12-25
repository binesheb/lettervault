#!/usr/bin/env bash
# LetterVault destructive clean reinstall.
#
# This script intentionally refuses to run until the repository has been converted
# to PostgreSQL. It removes LetterVault containers, project volumes
# and configuration, deletes the old .env, and then runs the PostgreSQL-aware install.sh.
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
  POSTGRES_ADMIN_PASSWORD="${POSTGRES_ADMIN_PASSWORD:-lettervault-reset-validation-only}" LETTERVAULT_DB_PASSWORD="${LETTERVAULT_DB_PASSWORD:-lettervault-reset-validation-only}" docker compose --project-name lettervault -f "$APP_DIR/docker-compose.yml" "$@"
}

# The installer resolves Compose implicitly; refuse alternate configuration before
# resetting so that both commands target the same installation.
[[ "$(basename "$APP_DIR")" == lettervault ]] || fail "Reset requires the canonical lettervault checkout directory."
[[ -z "${COMPOSE_FILE:-}" && -z "${COMPOSE_PROJECT_NAME:-}" && -z "${COMPOSE_ENV_FILES:-}" && -z "${COMPOSE_PROFILES:-}" ]] || fail "Remove Compose environment overrides before a reset."
for override in compose.yml compose.yaml compose.override.yml compose.override.yaml docker-compose.yaml docker-compose.override.yml docker-compose.override.yaml; do
  [[ ! -e "$override" && ! -L "$override" ]] || fail "Unexpected Compose override $override; refusing reset."
done
[[ ! -L .env && ( ! -e .env || -f .env ) ]] || fail "Unexpected .env type."
if [[ -f .env ]] && grep -Eq '^[[:space:]]*(export[[:space:]]+)?COMPOSE_' .env; then
  fail "Compose overrides in .env are not supported for reset."
fi

[[ -f docker-compose.yml && ! -L docker-compose.yml ]] || fail "docker-compose.yml was not found in $APP_DIR."
[[ -f install.sh ]] || fail "install.sh was not found in $APP_DIR."
command -v docker >/dev/null 2>&1 || fail "Docker is required."
command -v python3 >/dev/null 2>&1 || fail "Python 3 is required for reset scope validation."
docker compose version >/dev/null 2>&1 || fail "Docker Compose v2 is required."
docker info >/dev/null 2>&1 || fail "Docker daemon is unavailable. Run with appropriate privileges."

# Safety gate: never run the old SQL Server installer by mistake.
SERVICES="$(compose_reset config --services)"
grep -qx 'postgres' <<<"$SERVICES" || fail "This checkout is not PostgreSQL-ready yet (Compose service 'postgres' is missing). Update the repository before running this reset."
if grep -qx 'sqlserver' <<<"$SERVICES"; then
  fail "SQL Server service is still configured. Refusing to erase anything."
fi
VOLUMES="$(compose_reset config --volumes)"
[[ "$(printf '%s\n' "$SERVICES" | LC_ALL=C sort)" == $'lettervault\npostgres' ]] || fail "Unexpected Compose services."
[[ "$(printf '%s\n' "$VOLUMES" | LC_ALL=C sort)" == $'lettervault_branding\nlettervault_files\npostgres_data' ]] || fail "Unexpected Compose volumes."

# Effective volume names must be private project names, not external/shared
# resources or custom local driver bind mounts. Validate without printing secrets.
compose_reset config --format json | python3 -c 'import json, sys
d=json.load(sys.stdin)
expected={"postgres_data","lettervault_files","lettervault_branding"}
if d.get("name")!="lettervault" or set(d.get("volumes",{}))!=expected: sys.exit(1)
for key, spec in d["volumes"].items():
    if spec.get("name")!="lettervault_"+key or spec.get("external") or spec.get("driver_opts") or spec.get("driver","local")!="local": sys.exit(1)
' || fail "Compose storage is not the expected dedicated LetterVault project layout."

# Inspect named resources before deletion, distinguishing absence from Docker
# inventory errors. Refuse unknown project resources and name collisions.
inventory(){
  CONTAINERS="$(docker container ls --all --format '{{.Names}}')" || fail "Cannot read container inventory."
  VOLUME_NAMES="$(docker volume ls --format '{{.Name}}')" || fail "Cannot read volume inventory."
  local owned svc name key labels
  owned="$(docker container ls --all --filter label=com.docker.compose.project=lettervault --format '{{.Names}}')" || fail "Cannot read project containers."
  while IFS= read -r name; do
    case "$name" in ""|lettervault|lettervault-postgres|lettervault-sql) ;; *) fail "Unexpected project container '$name'." ;; esac
  done <<<"$owned"
  owned="$(docker volume ls --filter label=com.docker.compose.project=lettervault --format '{{.Name}}')" || fail "Cannot read project volumes."
  while IFS= read -r name; do
    case "$name" in ""|lettervault_postgres_data|lettervault_lettervault_sql|lettervault_lettervault_files|lettervault_lettervault_branding) ;; *) fail "Unexpected project volume '$name'." ;; esac
  done <<<"$owned"
  for name in lettervault lettervault-postgres lettervault-sql; do
    grep -Fxq "$name" <<<"$CONTAINERS" || continue
    case "$name" in lettervault) svc=lettervault;; lettervault-postgres) svc=postgres;; lettervault-sql) svc=sqlserver;; esac
    labels="$(docker container inspect --format '{{index .Config.Labels "com.docker.compose.project"}} {{index .Config.Labels "com.docker.compose.service"}}' "$name")" || fail "Cannot inspect $name."
    [[ "$labels" == "lettervault $svc" ]] || fail "Unverified ownership of $name."
  done
  for key in postgres_data lettervault_sql lettervault_files lettervault_branding; do
    name="lettervault_$key"
    grep -Fxq "$name" <<<"$VOLUME_NAMES" || continue
    labels="$(docker volume inspect --format '{{index .Labels "com.docker.compose.project"}} {{index .Labels "com.docker.compose.volume"}}' "$name")" || fail "Cannot inspect $name."
    [[ "$labels" == "lettervault $key" ]] || fail "Unverified ownership of $name."
  done
}
inventory


cat <<'WARNING'

======================================================================
                 DESTRUCTIVE LETTERVAULT RESET
======================================================================
This will permanently delete:
  - LetterVault PostgreSQL database and all records
  - All uploaded correspondence/PDF files
  - All branding/logo assets
  - LetterVault containers and project network
  - Existing LetterVault .env credentials and setup token

The Git working tree and source files will NOT be deleted.
NO BACKUP will be created. This loss is irreversible without an existing backup.
Only ownership-verified LetterVault resources will be removed.
======================================================================

WARNING

read -r -p 'Type ERASE LETTERVAULT DATA to continue: ' CONFIRM
[[ "$CONFIRM" == "ERASE LETTERVAULT DATA" ]] || {
  info "Reset cancelled. Nothing was changed."
  exit 0
}

# Recheck immediately before mutation, in case resources changed while waiting
# for confirmation. Do not use --volumes or image removal; only delete the
# exact verified volume names below.
inventory
info "Stopping and removing the current LetterVault Compose project..."
compose_reset down
inventory
if grep -Fxq lettervault-sql <<<"$CONTAINERS"; then
  docker rm -f lettervault-sql
fi
for key in postgres_data lettervault_sql lettervault_files lettervault_branding; do
  volume="lettervault_$key"
  if grep -Fxq "$volume" <<<"$VOLUME_NAMES"; then
    info "Removing LetterVault volume: $volume"
    docker volume rm "$volume"
  fi
done

# Any inventory failure is fatal. The old configuration is retained unless
# removal has been positively verified.
inventory
for name in lettervault lettervault-postgres lettervault-sql; do
  if grep -Fxq "$name" <<<"$CONTAINERS"; then fail "Container '$name' still exists; installer was not started."; fi
done
for key in postgres_data lettervault_sql lettervault_files lettervault_branding; do
  if grep -Fxq "lettervault_$key" <<<"$VOLUME_NAMES"; then fail "Volume lettervault_$key still exists; installer was not started."; fi
done
if [[ -f .env ]]; then
  rm -f -- .env
  info "Removed old LetterVault .env configuration."
fi

info "Starting the PostgreSQL-aware installer..."
exec bash ./install.sh
