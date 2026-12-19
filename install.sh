#!/usr/bin/env bash
# Idempotent LetterVault installer. Existing .env secrets and Docker volumes are preserved.
set -Eeuo pipefail

APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
cd "$APP_DIR"

GREEN='\033[0;32m'; YELLOW='\033[1;33m'; RED='\033[0;31m'; NC='\033[0m'
info(){ echo -e "${GREEN}[LetterVault]${NC} $*"; }
warn(){ echo -e "${YELLOW}[Warning]${NC} $*"; }
fail(){ echo -e "${RED}[Error]${NC} $*" >&2; exit 1; }

# Set or replace one .env key without touching unrelated secrets or settings.
set_env_value(){
  local key="$1" value="$2"
  if grep -q "^${key}=" .env; then
    sed -i "s|^${key}=.*|${key}=${value}|" .env
  else
    printf '\n%s=%s\n' "$key" "$value" >> .env
  fi
}

echo
echo "========================================="
echo "       LetterVault Installation"
echo " Jayalakshmi Silks Correspondence System"
echo "========================================="
echo

command -v docker >/dev/null 2>&1 || fail "Docker is not installed. Install Docker Engine and the Compose plugin."
docker compose version >/dev/null 2>&1 || fail "Docker Compose plugin is missing."
command -v curl >/dev/null 2>&1 || fail "curl is required. Install it with: sudo apt-get install -y curl"
command -v openssl >/dev/null 2>&1 || fail "openssl is required. Install it with: sudo apt-get install -y openssl"

DEFAULT_PORT=3000
if [[ -f .env ]]; then
  CURRENT_PORT="$(sed -n 's/^LETTERVAULT_PORT=//p' .env | tail -n1)"
  [[ "$CURRENT_PORT" =~ ^[0-9]+$ ]] && DEFAULT_PORT="$CURRENT_PORT"
fi
read -r -p "Web GUI port [${DEFAULT_PORT}]: " PORT
PORT="${PORT:-$DEFAULT_PORT}"
[[ "$PORT" =~ ^[0-9]+$ ]] && (( PORT >= 1 && PORT <= 65535 )) || fail "Enter a valid TCP port between 1 and 65535."

if command -v ss >/dev/null 2>&1 && ss -ltnH | awk -v suffix=":${PORT}" '$4 ~ (suffix "$") { found=1 } END { exit !found }'; then
  EXISTING_PORT=""
  [[ -f .env ]] && EXISTING_PORT="$(sed -n 's/^LETTERVAULT_PORT=//p' .env | tail -n1)"
  if [[ "$EXISTING_PORT" != "$PORT" ]] || ! docker compose ps --status running --services 2>/dev/null | grep -qx lettervault; then
    fail "Port $PORT is already in use. Choose another port."
  fi
fi

NEW_CREDENTIALS=0
NEW_SETUP_TOKEN=0
if [[ ! -f .env ]]; then
  info "Creating private environment configuration..."
  DB_PASS="Lv$(openssl rand -hex 24)aA1!"
  SETUP_TOKEN="$(openssl rand -hex 24)"
  cat > .env <<EOF
SA_PASSWORD=$DB_PASS
LETTERVAULT_COMPANY_NAME=Jayalakshmi Silks Pvt Ltd
LETTERVAULT_SETUP_TOKEN=$SETUP_TOKEN
LETTERVAULT_PORT=$PORT
LETTERVAULT_BIND_ADDRESS=0.0.0.0
EOF
  chmod 600 .env
  NEW_CREDENTIALS=1
  NEW_SETUP_TOKEN=1
else
  info "Existing .env found. Preserving database settings and persistent data."
  if grep -q '^LETTERVAULT_PORT=' .env; then
    sed -i "s/^LETTERVAULT_PORT=.*/LETTERVAULT_PORT=$PORT/" .env
  else
    printf '\nLETTERVAULT_PORT=%s\n' "$PORT" >> .env
  fi
  if ! grep -q '^LETTERVAULT_BIND_ADDRESS=' .env; then
    printf '\nLETTERVAULT_BIND_ADDRESS=0.0.0.0\n' >> .env
    info "Defaulted application binding to all host interfaces for trusted-LAN access."
  fi
  SETUP_TOKEN="$(sed -n 's/^LETTERVAULT_SETUP_TOKEN=//p' .env | tail -n1)"
  if [[ -z "$SETUP_TOKEN" ]]; then
    SETUP_TOKEN="$(openssl rand -hex 24)"
    if grep -q '^LETTERVAULT_SETUP_TOKEN=' .env; then
      sed -i "s/^LETTERVAULT_SETUP_TOKEN=.*/LETTERVAULT_SETUP_TOKEN=$SETUP_TOKEN/" .env
    else
      printf '\nLETTERVAULT_SETUP_TOKEN=%s\n' "$SETUP_TOKEN" >> .env
    fi
    NEW_SETUP_TOKEN=1
  fi
  chmod 600 .env
fi

# The operator selected trusted-LAN HTTP. The app binds to the LAN interfaces.
# SameAsRequest cookies remain Secure when HTTPS is later forwarded by Nginx.
set_env_value LETTERVAULT_BIND_ADDRESS 0.0.0.0
set_env_value LETTERVAULT_ALLOW_INSECURE_HTTP true
chmod 600 .env

docker info >/dev/null 2>&1 || fail "Docker daemon is unavailable or your user lacks permission. Start Docker and rerun with sudo."

info "Validating Docker Compose configuration..."
docker compose config -q
info "Building LetterVault web application..."
docker compose build lettervault
info "Starting LetterVault and SQL Server..."
docker compose up -d

info "Waiting for the web application to become ready..."
READY=0
for attempt in $(seq 1 90); do
  STATUS="$(curl --silent --output /dev/null --write-out '%{http_code}' --max-time 5 "http://127.0.0.1:$PORT/Account/Login" || true)"
  if [[ "$STATUS" == "200" || "$STATUS" == "302" ]]; then READY=1; break; fi
  if ! docker compose ps --status running --services | grep -qx lettervault; then
    warn "Application container is not running. Recent logs:"
    docker compose logs --tail=80 lettervault sqlserver || true
    fail "LetterVault did not start. Resolve the error and rerun ./install.sh."
  fi
  sleep 2
done
if [[ "$READY" -ne 1 ]]; then
  docker compose logs --tail=100 lettervault sqlserver || true
  fail "Timed out waiting for LetterVault. Containers and persistent volumes have been left intact."
fi

echo
echo "========================================="
info "LetterVault containers are running in trusted-LAN HTTP mode."
echo "LAN access: http://<SERVER-LAN-IP>:$PORT"
echo "Local access: http://127.0.0.1:$PORT"
echo "========================================="
if [[ "$NEW_CREDENTIALS" -eq 1 ]]; then
  info "Open http://<SERVER-LAN-IP>:$PORT from a trusted device on the same LAN and complete first-run setup."
  info "Create the company profile and initial Superadmin account in your browser."
fi
if [[ "$NEW_SETUP_TOKEN" -eq 1 ]]; then
  warn "Enter this one-time setup token in the browser. Save it securely; it is shown only when generated:"
  echo "$SETUP_TOKEN"
fi
warn "HTTP does not encrypt credentials or session cookies. Use ONLY on a trusted LAN; never expose this port to the internet or untrusted Wi-Fi."
warn "Keep .env private. It contains the SQL Server database secret and setup token."
echo
echo "Useful commands:"
echo "  docker compose ps"
echo "  docker compose logs -f"
echo "  docker compose restart"
echo "  docker compose down              # keeps data volumes"
echo
warn "Before staff/public use: deploy HTTPS through Nginx, set LETTERVAULT_TRUSTED_PROXY to the proxy IP, restrict direct app-port access, select a production SQL Server edition, and test backup/restore."
