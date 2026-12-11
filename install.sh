#!/usr/bin/env bash
set -Eeuo pipefail

APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
cd "$APP_DIR"

GREEN='\033[0;32m'; YELLOW='\033[1;33m'; RED='\033[0;31m'; NC='\033[0m'
info(){ echo -e "${GREEN}[LetterVault]${NC} $*"; }
warn(){ echo -e "${YELLOW}[Warning]${NC} $*"; }
fail(){ echo -e "${RED}[Error]${NC} $*" >&2; exit 1; }

echo
echo "========================================="
echo "       LetterVault Installation"
echo " Jayalakshmi Silks Correspondence System"
echo "========================================="
echo

command -v docker >/dev/null 2>&1 || fail "Docker is not installed. Install Docker Engine and the Compose plugin, then run this installer again."
docker compose version >/dev/null 2>&1 || fail "Docker Compose plugin is missing. Install the Docker Compose plugin."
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

PORT_IN_USE=0
if command -v ss >/dev/null 2>&1 && ss -ltnH | awk -v suffix=":${PORT}" '$4 ~ (suffix "$") { found=1 } END { exit !found }'; then
  PORT_IN_USE=1
fi
# Permit reruns when the current LetterVault container already owns this port.
if [[ "$PORT_IN_USE" -eq 1 ]]; then
  EXISTING_PORT=""
  if [[ -f .env ]]; then EXISTING_PORT="$(sed -n 's/^LETTERVAULT_PORT=//p' .env | tail -n1)"; fi
  if [[ "$EXISTING_PORT" != "$PORT" ]] || ! docker compose ps --status running --services 2>/dev/null | grep -qx lettervault; then
    fail "Port $PORT is already in use. Choose another port."
  fi
fi

if [[ ! -f .env ]]; then
  info "Creating private environment configuration..."
  read -r -p "Administrator username [admin]: " ADMIN_USER
  ADMIN_USER="${ADMIN_USER:-admin}"
  [[ "$ADMIN_USER" =~ ^[A-Za-z0-9._-]{3,50}$ ]] || fail "Username must be 3-50 characters (letters, numbers, dot, underscore or hyphen)."
  ADMIN_PASS="$(openssl rand -hex 16)"
  DB_PASS="Lv$(openssl rand -hex 24)aA1!"
  cat > .env <<EOF
SA_PASSWORD=$DB_PASS
LETTERVAULT_ADMIN_USERNAME=$ADMIN_USER
LETTERVAULT_ADMIN_PASSWORD=$ADMIN_PASS
LETTERVAULT_COMPANY_NAME=Jayalakshmi Silks Pvt Ltd
LETTERVAULT_PORT=$PORT
EOF
  chmod 600 .env
  NEW_CREDENTIALS=1
else
  info "Existing .env found. Preserving database and administrator credentials."
  if grep -q '^LETTERVAULT_PORT=' .env; then
    sed -i "s/^LETTERVAULT_PORT=.*/LETTERVAULT_PORT=$PORT/" .env
  else
    printf '\nLETTERVAULT_PORT=%s\n' "$PORT" >> .env
  fi
  chmod 600 .env
  NEW_CREDENTIALS=0
fi

if ! docker info >/dev/null 2>&1; then
  fail "Docker daemon is unavailable or your user lacks permission. Start Docker and rerun with sudo."
fi

info "Validating Docker Compose configuration..."
docker compose config -q

info "Building LetterVault web application..."
docker compose build lettervault

info "Starting LetterVault and SQL Server..."
docker compose up -d

info "Waiting for the web application to become ready..."
READY=0
for attempt in $(seq 1 90); do
  if curl --silent --show-error --fail "http://127.0.0.1:$PORT/Account/Login" >/dev/null 2>&1; then
    READY=1
    break
  fi
  if ! docker compose ps --status running --services | grep -qx lettervault; then
    warn "Application container is not running. Recent logs:"
    docker compose logs --tail=80 lettervault || true
    fail "LetterVault did not start. Resolve the error and rerun ./install.sh."
  fi
  sleep 2
done

if [[ "$READY" -ne 1 ]]; then
  docker compose logs --tail=100 lettervault sqlserver || true
  fail "Timed out waiting for LetterVault. Containers and persistent volumes have been left intact."
fi

SERVER_IP="$(hostname -I 2>/dev/null | awk '{print $1}')"
echo
echo "========================================="
info "LetterVault is running."
echo "Web GUI: http://${SERVER_IP:-SERVER-IP}:$PORT"
echo "Local:   http://127.0.0.1:$PORT"
echo "========================================="
if [[ "$NEW_CREDENTIALS" -eq 1 ]]; then
  echo
  warn "Save this initial administrator password now. It is shown only during first installation:"
  echo "Username: $ADMIN_USER"
  echo "Password: $ADMIN_PASS"
  echo
  warn "Keep .env private. It contains the initial credentials and database secret."
fi
echo
echo "Useful commands:"
echo "  docker compose ps"
echo "  docker compose logs -f"
echo "  docker compose restart"
echo "  docker compose down              # keeps data volumes"
echo "  docker compose down -v           # DELETES database and PDF data"
echo
warn "Before staff use: configure HTTPS, review SQL Server licensing, and test backup/restore."
