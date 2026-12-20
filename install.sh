#!/usr/bin/env bash
# Idempotent LetterVault installer. Preserves existing PostgreSQL and file volumes.
set -Eeuo pipefail

APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
cd "$APP_DIR"

GREEN='\033[0;32m'; YELLOW='\033[1;33m'; RED='\033[0;31m'; NC='\033[0m'
info(){ echo -e "${GREEN}[LetterVault]${NC} $*"; }
warn(){ echo -e "${YELLOW}[Warning]${NC} $*"; }
fail(){ echo -e "${RED}[Error]${NC} $*" >&2; exit 1; }
set_env_value(){
  local key="$1" value="$2"
  if grep -q "^${key}=" .env; then sed -i "s|^${key}=.*|${key}=${value}|" .env
  else printf '\n%s=%s\n' "$key" "$value" >> .env; fi
}
# Compose interpolates required secrets even for read-only commands such as
# "config --services". Use disposable values for the service-name preflight
# before a fresh .env exists; real credentials are generated below before any
# Compose validation, build or startup operation.
compose_preflight(){
  POSTGRES_ADMIN_PASSWORD="${POSTGRES_ADMIN_PASSWORD:-lettervault-preflight-only}" \
  LETTERVAULT_DB_PASSWORD="${LETTERVAULT_DB_PASSWORD:-lettervault-preflight-only}" \
    docker compose "$@"
}

[[ -f docker-compose.yml && -f ops/postgres/10-create-app-role.sh ]] || fail "Run this script from a complete PostgreSQL LetterVault checkout."

# PostgreSQL sources this init script as its unprivileged OS user. Git checkouts,
# archives or restrictive umasks can leave it unreadable; normalize it before
# Docker mounts it. This is part of installation, not a manual host-side step.
bash ops/postgres/prepare-init-script.sh "$APP_DIR/ops/postgres/10-create-app-role.sh" || fail "Could not prepare PostgreSQL init script permissions."
command -v docker >/dev/null 2>&1 || fail "Docker is not installed."
docker compose version >/dev/null 2>&1 || fail "Docker Compose v2 plugin is required."
command -v curl >/dev/null 2>&1 || fail "curl is required."
command -v openssl >/dev/null 2>&1 || fail "openssl is required."
docker info >/dev/null 2>&1 || fail "Docker daemon is unavailable. Run with appropriate privileges."

# Never try to layer PostgreSQL over the old SQL Server deployment. The
# explicit reinstall script is the only supported destructive transition.
if docker container inspect lettervault-sql >/dev/null 2>&1; then
  fail "Legacy SQL Server container detected. Do not run install.sh over it. Use reinstall.sh only if all old LetterVault data may be permanently deleted."
fi
if docker volume inspect lettervault_lettervault_sql >/dev/null 2>&1; then
  fail "Legacy SQL Server data volume detected. Do not run install.sh over it. Use reinstall.sh only if all old LetterVault data may be permanently deleted."
fi

SERVICES="$(compose_preflight config --services)"
grep -qx postgres <<<"$SERVICES" || fail "PostgreSQL Compose service is missing."
if grep -qx sqlserver <<<"$SERVICES"; then fail "SQL Server is still configured; refusing to install."; fi

DEFAULT_PORT=3000
if [[ -f .env ]]; then
  CURRENT_PORT="$(sed -n 's/^LETTERVAULT_PORT=//p' .env | tail -n1)"
  [[ "$CURRENT_PORT" =~ ^[0-9]+$ ]] && DEFAULT_PORT="$CURRENT_PORT"
fi
read -r -p "Web GUI port [${DEFAULT_PORT}]: " PORT
PORT="${PORT:-$DEFAULT_PORT}"
[[ "$PORT" =~ ^[0-9]+$ ]] && (( PORT >= 1 && PORT <= 65535 )) || fail "Enter a valid TCP port."

if command -v ss >/dev/null 2>&1 && ss -ltnH | awk -v suffix=":${PORT}" '$4 ~ (suffix "$") { found=1 } END { exit !found }'; then
  EXISTING_PORT=""
  [[ -f .env ]] && EXISTING_PORT="$(sed -n 's/^LETTERVAULT_PORT=//p' .env | tail -n1)"
  LETTERVAULT_RUNNING="$(docker container inspect --format '{{.State.Running}}' lettervault 2>/dev/null || true)"
  if [[ "$EXISTING_PORT" != "$PORT" ]] || [[ "$LETTERVAULT_RUNNING" != "true" ]]; then
    fail "Port $PORT is already in use. Choose another port."
  fi
fi

NEW_SETUP_TOKEN=0
PROJECT_NAME="${COMPOSE_PROJECT_NAME:-$(basename "$APP_DIR")}"
if [[ ! -f .env ]]; then
  if docker volume inspect "${PROJECT_NAME}_postgres_data" >/dev/null 2>&1; then
    fail "An existing PostgreSQL volume was found but .env is missing. Restore the original .env or use the approved credential-recovery procedure; refusing to generate replacement credentials."
  fi
  info "Creating private environment configuration..."
  POSTGRES_ADMIN_PASSWORD="$(openssl rand -hex 32)"
  LETTERVAULT_DB_PASSWORD="$(openssl rand -hex 32)"
  SETUP_TOKEN="$(openssl rand -hex 24)"
  cat > .env <<EOF
POSTGRES_ADMIN_PASSWORD=$POSTGRES_ADMIN_PASSWORD
LETTERVAULT_DB_PASSWORD=$LETTERVAULT_DB_PASSWORD
LETTERVAULT_COMPANY_NAME=Jayalakshmi Silks Pvt Ltd
LETTERVAULT_TIME_ZONE=Asia/Kolkata
LETTERVAULT_SETUP_TOKEN=$SETUP_TOKEN
LETTERVAULT_PORT=$PORT
LETTERVAULT_BIND_ADDRESS=0.0.0.0
LETTERVAULT_ALLOW_INSECURE_HTTP=true
EOF
  NEW_SETUP_TOKEN=1
else
  info "Existing .env found. Preserving current settings and generating only missing PostgreSQL secrets."
  [[ -n "$(sed -n 's/^POSTGRES_ADMIN_PASSWORD=//p' .env | tail -n1)" ]] || set_env_value POSTGRES_ADMIN_PASSWORD "$(openssl rand -hex 32)"
  [[ -n "$(sed -n 's/^LETTERVAULT_DB_PASSWORD=//p' .env | tail -n1)" ]] || set_env_value LETTERVAULT_DB_PASSWORD "$(openssl rand -hex 32)"
  SETUP_TOKEN="$(sed -n 's/^LETTERVAULT_SETUP_TOKEN=//p' .env | tail -n1)"
  if [[ -z "$SETUP_TOKEN" ]]; then
    SETUP_TOKEN="$(openssl rand -hex 24)"
    set_env_value LETTERVAULT_SETUP_TOKEN "$SETUP_TOKEN"
    NEW_SETUP_TOKEN=1
  fi
  set_env_value LETTERVAULT_PORT "$PORT"
  grep -q '^LETTERVAULT_TIME_ZONE=' .env || set_env_value LETTERVAULT_TIME_ZONE Asia/Kolkata
  grep -q '^LETTERVAULT_BIND_ADDRESS=' .env || set_env_value LETTERVAULT_BIND_ADDRESS 0.0.0.0
fi
QUESTPDF_LICENSE="$(sed -n 's/^LETTERVAULT_QUESTPDF_LICENSE=//p' .env | tail -n1)"
if [[ -z "$QUESTPDF_LICENSE" ]]; then
  cat <<'LICENCE'
QuestPDF licence selection is a legal/commercial decision for the deploying legal entity.
Community is available to eligible individuals and businesses with annual gross revenue
under USD 1,000,000, qualifying charities, academic institutions and open-source projects.
Public-sector entities and publicly traded companies are not eligible. Larger businesses
must select a purchased Professional or Enterprise licence. Do not guess.
LICENCE
  [[ -t 0 ]] || fail "Set LETTERVAULT_QUESTPDF_LICENSE=Community, Professional or Enterprise in .env after confirming eligibility."
  read -r -p "Select QuestPDF licence [Community/Professional/Enterprise]: " QUESTPDF_LICENSE
  case "$QUESTPDF_LICENSE" in
    Community|Professional|Enterprise) set_env_value LETTERVAULT_QUESTPDF_LICENSE "$QUESTPDF_LICENSE" ;;
    *) fail "Invalid QuestPDF licence selection. No containers were started." ;;
  esac
fi
case "$QUESTPDF_LICENSE" in
  Community|Professional|Enterprise) ;;
  *) fail "Invalid LETTERVAULT_QUESTPDF_LICENSE. Use Community, Professional or Enterprise." ;;
esac

chmod 600 .env

info "Validating PostgreSQL Compose configuration..."
docker compose config -q
info "Building LetterVault application..."
docker compose build lettervault
info "Preparing persistent application volumes for the non-root container user..."
docker compose stop lettervault >/dev/null 2>&1 || true
docker compose run --rm --no-deps --cap-add CHOWN --user 0 --entrypoint /bin/sh lettervault -ec 'mkdir -p /app/App_Data/letters /app/App_Data/branding && chown -R "${APP_UID:-1654}:${APP_UID:-1654}" /app/App_Data/letters /app/App_Data/branding'
info "Starting PostgreSQL and LetterVault..."
docker compose up -d

info "Waiting for PostgreSQL health..."
PG_READY=0
for attempt in $(seq 1 90); do
  PG_STATUS="$(docker inspect --format '{{if .State.Health}}{{.State.Health.Status}}{{else}}starting{{end}}' lettervault-postgres 2>/dev/null || true)"
  if [[ "$PG_STATUS" == healthy ]]; then PG_READY=1; break; fi
  if ! docker compose ps --status running --services | grep -qx postgres; then
    docker compose logs --tail=100 postgres || true
    fail "PostgreSQL stopped during startup."
  fi
  sleep 2
done
[[ "$PG_READY" -eq 1 ]] || { docker compose logs --tail=100 postgres; fail "PostgreSQL did not become healthy."; }

info "Waiting for the web application and schema migration..."
READY=0
for attempt in $(seq 1 90); do
  STATUS="$(curl --silent --output /dev/null --write-out '%{http_code}' --max-time 5 "http://127.0.0.1:$PORT/Account/Login" || true)"
  if [[ "$STATUS" == 200 || "$STATUS" == 302 ]]; then READY=1; break; fi
  if ! docker compose ps --status running --services | grep -qx lettervault; then
    docker compose logs --tail=100 lettervault postgres || true
    fail "LetterVault stopped. Resolve the error and rerun install.sh."
  fi
  sleep 2
done
if [[ "$READY" -ne 1 ]]; then
  docker compose logs --tail=120 lettervault postgres || true
  fail "Timed out waiting for LetterVault. Persistent volumes have been left intact."
fi

echo
info "LetterVault is running."
echo "LAN access: http://<SERVER-LAN-IP>:$PORT"
echo "Local access: http://127.0.0.1:$PORT"
warn "Trusted-LAN HTTP is enabled. HTTP does not encrypt credentials or session cookies; firewall this port to trusted LAN clients only."
warn "Do not expose this port to the internet or guest Wi-Fi. Configure Nginx HTTPS and trusted proxy before wider use."
warn "Keep .env private (mode 600); it contains PostgreSQL credentials and the one-time setup token."
if [[ "$NEW_SETUP_TOKEN" -eq 1 ]]; then
  info "Use this one-time setup token in the browser. Store it securely; it is shown only when generated:"
  echo "$SETUP_TOKEN"
else
  info "The existing setup token was preserved. Retrieve it locally from the protected .env file if first-run setup is still pending."
fi
echo
echo "Useful commands:"
echo "  docker compose ps"
echo "  docker compose logs -f lettervault"
echo "  docker compose logs -f postgres"
echo "  docker compose down              # keeps all data volumes"
echo
warn "PostgreSQL is not published on the host. The app connects over the private Compose network."
