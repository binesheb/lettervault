#!/usr/bin/env bash
# Read-only inventory for an existing LetterVault deployment. Never prints .env
# or container environment variables, and never starts/stops/recreates containers.
set -Eeuo pipefail
export LC_ALL=C
report() { printf '%s\n' "$*"; }
blocked() { report "RESULT: BLOCKED — $*"; exit 1; }
command -v git >/dev/null || blocked "Git is unavailable."
command -v docker >/dev/null || blocked "Docker is unavailable."
git rev-parse --is-inside-work-tree >/dev/null 2>&1 || blocked "Run from the deployed LetterVault checkout."
[[ -f docker-compose.yml && -f .env ]] || blocked "No installed LetterVault Compose file or .env in the current directory."
checkout="$(git rev-parse --verify HEAD)" || blocked "Cannot identify the source checkout."
[[ "$checkout" =~ ^[0-9a-f]{40}$ ]] || blocked "Unexpected checkout revision."
report "Checkout commit: $checkout (not proof of the running application revision)"
changes="$(git status --porcelain --untracked-files=normal)" || blocked "Cannot check checkout status."
if [[ -n "$changes" ]]; then report "Checkout state: DIRTY (local changes must be preserved)"; else report "Checkout state: clean"; fi
containers="$(docker container ls --all --format '{{.Names}}' 2>/dev/null)" || blocked "Cannot read Docker inventory."
has_container() { grep -Fxq -- "$1" <<<"$containers"; }
inspect() { docker container inspect --format "$2" "$1" 2>/dev/null; }
project_of() { inspect "$1" '{{index .Config.Labels "com.docker.compose.project"}}'; }
service_of() { inspect "$1" '{{index .Config.Labels "com.docker.compose.service"}}'; }
running_of() { inspect "$1" '{{.State.Running}}'; }
mount_at() {
  # The caller supplies only fixed, trusted mount destinations.
  inspect "$1" "{{range .Mounts}}{{if eq .Destination \"$2\"}}{{.Type}} {{.Name}}{{end}}{{end}}"
}
if has_container lettervault-sql; then
  report "Legacy SQL Server container: present"
  blocked "Legacy SQL Server requires separate data-retention/migration review, even if PostgreSQL is also present. Do not reinstall or update."
fi
has_container lettervault || blocked "Application container absent; distinguish fresh install from recovery before proceeding."
has_container lettervault-postgres || blocked "PostgreSQL container absent; database engine is not established."
project="$(project_of lettervault)" || blocked "Cannot inspect application Compose labels."
[[ "$project" =~ ^[a-z0-9][a-z0-9_-]*$ ]] || blocked "Unexpected or absent Compose project label."
[[ "$(service_of lettervault)" == lettervault ]] || blocked "Application service label does not match."
[[ "$(project_of lettervault-postgres)" == "$project" && "$(service_of lettervault-postgres)" == postgres ]] || blocked "Database Compose project/service does not match application."
# Match the existing backup/restore scripts' project-name resolution. They
# construct named volume arguments, so a mismatch could target empty volumes.
configured_project="${COMPOSE_PROJECT_NAME:-$(sed -n 's/^COMPOSE_PROJECT_NAME=//p' .env | tail -n1)}"
expected_project="${configured_project:-$(basename "$PWD" | tr '[:upper:]' '[:lower:]')}"
[[ "$project" == "$expected_project" ]] || blocked "Compose project differs from the backup/restore project-name calculation."
report "Compose project: $project"
app_image="$(inspect lettervault '{{.Image}}')" || blocked "Cannot inspect application image."
[[ "$app_image" =~ ^sha256:[0-9a-f]{64}$ ]] || blocked "Unexpected application image ID."
report "Application container image ID: $app_image"
# An image without a revision label cannot prove which source built it.
revision="$(docker image inspect --format '{{index .Config.Labels "org.opencontainers.image.revision"}}' "$app_image" 2>/dev/null)" || revision=""
if [[ "$revision" =~ ^[0-9a-f]{40}$ ]]; then report "Image revision label: $revision"; else report "Image revision label: UNKNOWN (confirm deployed revision from build/deployment records)"; fi
check_mount() {
  local container="$1" dest="$2" key="$3" expected actual labels
  expected="${project}_${key}"
  actual="$(mount_at "$container" "$dest")" || blocked "Cannot inspect $key mount."
  [[ "$actual" == "volume $expected" ]] || blocked "Unexpected $key mount; do not guess volume names."
  labels="$(docker volume inspect --format '{{index .Labels "com.docker.compose.project"}} {{index .Labels "com.docker.compose.volume"}}' "$expected" 2>/dev/null)" || blocked "Cannot inspect $key volume."
  [[ "$labels" == "$project $key" ]] || blocked "Unexpected $key volume ownership labels."
  report "Verified mount: $key -> $expected"
}
check_mount lettervault /app/App_Data/letters lettervault_files
check_mount lettervault /app/App_Data/branding lettervault_branding
check_mount lettervault-postgres /var/lib/postgresql postgres_data
[[ "$(running_of lettervault-postgres)" == true ]] || blocked "PostgreSQL is not running."
[[ "$(running_of lettervault)" == true ]] || blocked "Application is not running."
# Query only the version; do not inspect credentials, rows, or connection strings.
version="$(docker exec lettervault-postgres psql -X -U postgres -d lettervault -tAc 'SHOW server_version_num' 2>/dev/null)" || blocked "Could not verify the PostgreSQL server version."
[[ "$version" =~ ^[0-9]+$ ]] || blocked "Unexpected PostgreSQL version response."
report "PostgreSQL server_version_num: $version"
[[ "$version" =~ ^18[0-9]{4}$ ]] || blocked "This release supports PostgreSQL 18 only."
[[ -z "$changes" ]] || blocked "Checkout contains local changes; preserve them before updating."
report "RESULT: PostgreSQL 18 storage layout identified; NOT deployment clearance."
report "Still required: confirmed running revision, isolated populated-data upgrade/restore, off-host backup, HTTPS and official print acceptance."
