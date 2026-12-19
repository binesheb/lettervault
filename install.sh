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
    info "Enabled direct access on server network interfaces."
  elif grep -q '^LETTERVAULT_BIND_ADDRESS=127\.0\.0\.1
  chmod 600 .env
  NEW_CREDENTIALS=0
  SETUP_TOKEN="$(sed -n 's/^LETTERVAULT_SETUP_TOKEN=//p' .env | tail -n1)"
  if [[ -z "$SETUP_TOKEN" ]]; then
    SETUP_TOKEN="$(openssl rand -hex 24)"
    if grep -q '^LETTERVAULT_SETUP_TOKEN=' .env; then
      sed -i "s/^LETTERVAULT_SETUP_TOKEN=.*/LETTERVAULT_SETUP_TOKEN=$SETUP_TOKEN/" .env
    else
      printf '\nLETTERVAULT_SETUP_TOKEN=%s\n' "$SETUP_TOKEN" >> .env
    fi
    NEW_SETUP_TOKEN=1
  else
    NEW_SETUP_TOKEN=0
  fi
  chmod 600 .env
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

echo
echo "========================================="
info "LetterVault containers are running and listening on all server network interfaces."
echo "Direct access URL: http://<SERVER-IP>:$PORT"
echo "Local health endpoint: http://127.0.0.1:$PORT"
echo "Detected server IPv4 addresses:"
hostname -I 2>/dev/null | tr ' ' '\n' | grep -E '^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+
echo "========================================="
if [[ "$NEW_CREDENTIALS" -eq 1 ]]; then
  echo
  info "Open the Direct access URL from a trusted LAN for initial setup. HTTP is unencrypted; do not use it over public/untrusted networks."
  info "Create the company profile and initial Superadmin account in your browser."
fi
if [[ "$NEW_SETUP_TOKEN" -eq 1 ]]; then
  echo
  warn "Enter this one-time setup token in the browser. Save it securely; it is shown only when generated:"
  echo "$SETUP_TOKEN"
  warn "Direct HTTP access is enabled for initial reachability/testing only. Login credentials and session traffic are not encrypted; use HTTPS before staff or public use."
  warn "Keep .env private. It contains the SQL Server database secret and setup token."
fi
echo
echo "Useful commands:"
echo "  docker compose ps"
echo "  docker compose logs -f"
echo "  docker compose restart"
echo "  docker compose down              # keeps data volumes"
echo "  docker compose down -v           # DELETES database and PDF data"
echo
warn "Before staff/public use: configure HTTPS, restrict TCP $PORT to trusted source networks in the host/network firewall, select a production SQL Server edition, and test backup/restore."
 .env; then
    sed -i 's/^LETTERVAULT_BIND_ADDRESS=.*/LETTERVAULT_BIND_ADDRESS=0.0.0.0/' .env
    info "Changed the previous loopback-only binding to 0.0.0.0 for direct IP:port access."
  fi
  chmod 600 .env
  NEW_CREDENTIALS=0
  SETUP_TOKEN="$(sed -n 's/^LETTERVAULT_SETUP_TOKEN=//p' .env | tail -n1)"
  if [[ -z "$SETUP_TOKEN" ]]; then
    SETUP_TOKEN="$(openssl rand -hex 24)"
    if grep -q '^LETTERVAULT_SETUP_TOKEN=' .env; then
      sed -i "s/^LETTERVAULT_SETUP_TOKEN=.*/LETTERVAULT_SETUP_TOKEN=$SETUP_TOKEN/" .env
    else
      printf '\nLETTERVAULT_SETUP_TOKEN=%s\n' "$SETUP_TOKEN" >> .env
    fi
    NEW_SETUP_TOKEN=1
  else
    NEW_SETUP_TOKEN=0
  fi
  chmod 600 .env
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

echo
echo "========================================="
info "LetterVault containers are running. Configure HTTPS reverse proxy before browser setup or login."
echo "Local HTTP health/bootstrap endpoint: http://127.0.0.1:$PORT"
echo "Local health endpoint: http://127.0.0.1:$PORT"
echo "========================================="
if [[ "$NEW_CREDENTIALS" -eq 1 ]]; then
  echo
  info "After configuring HTTPS reverse proxy, open its HTTPS hostname and complete the first-run setup wizard."
  info "Create the company profile and initial Superadmin account in your browser."
fi
if [[ "$NEW_SETUP_TOKEN" -eq 1 ]]; then
  echo
  warn "Enter this one-time setup token in the browser. Save it securely; it is shown only when generated:"
  echo "$SETUP_TOKEN"
  warn "Do not use the HTTP bootstrap URLs for setup or login. Open LetterVault only through its HTTPS reverse-proxy hostname."
  warn "Keep .env private. It contains the SQL Server database secret and setup token."
fi
echo
echo "Useful commands:"
echo "  docker compose ps"
echo "  docker compose logs -f"
echo "  docker compose restart"
echo "  docker compose down              # keeps data volumes"
echo "  docker compose down -v           # DELETES database and PDF data"
echo
warn "Before setup or staff use: configure HTTPS, restrict the application port, select a production SQL Server edition, and test backup/restore."
 | while read -r address; do
  echo "  http://$address:$PORT"
done
echo "========================================="
if [[ "$NEW_CREDENTIALS" -eq 1 ]]; then
  echo
  info "After configuring HTTPS reverse proxy, open its HTTPS hostname and complete the first-run setup wizard."
  info "Create the company profile and initial Superadmin account in your browser."
fi
if [[ "$NEW_SETUP_TOKEN" -eq 1 ]]; then
  echo
  warn "Enter this one-time setup token in the browser. Save it securely; it is shown only when generated:"
  echo "$SETUP_TOKEN"
  warn "Do not use the HTTP bootstrap URLs for setup or login. Open LetterVault only through its HTTPS reverse-proxy hostname."
  warn "Keep .env private. It contains the SQL Server database secret and setup token."
fi
echo
echo "Useful commands:"
echo "  docker compose ps"
echo "  docker compose logs -f"
echo "  docker compose restart"
echo "  docker compose down              # keeps data volumes"
echo "  docker compose down -v           # DELETES database and PDF data"
echo
warn "Before setup or staff use: configure HTTPS, restrict the application port, select a production SQL Server edition, and test backup/restore."
 .env; then
    sed -i 's/^LETTERVAULT_BIND_ADDRESS=.*/LETTERVAULT_BIND_ADDRESS=0.0.0.0/' .env
    info "Changed the previous loopback-only binding to 0.0.0.0 for direct IP:port access."
  fi
  chmod 600 .env
  NEW_CREDENTIALS=0
  SETUP_TOKEN="$(sed -n 's/^LETTERVAULT_SETUP_TOKEN=//p' .env | tail -n1)"
  if [[ -z "$SETUP_TOKEN" ]]; then
    SETUP_TOKEN="$(openssl rand -hex 24)"
    if grep -q '^LETTERVAULT_SETUP_TOKEN=' .env; then
      sed -i "s/^LETTERVAULT_SETUP_TOKEN=.*/LETTERVAULT_SETUP_TOKEN=$SETUP_TOKEN/" .env
    else
      printf '\nLETTERVAULT_SETUP_TOKEN=%s\n' "$SETUP_TOKEN" >> .env
    fi
    NEW_SETUP_TOKEN=1
  else
    NEW_SETUP_TOKEN=0
  fi
  chmod 600 .env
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

echo
echo "========================================="
info "LetterVault containers are running. Configure HTTPS reverse proxy before browser setup or login."
echo "Local HTTP health/bootstrap endpoint: http://127.0.0.1:$PORT"
echo "Local health endpoint: http://127.0.0.1:$PORT"
echo "========================================="
if [[ "$NEW_CREDENTIALS" -eq 1 ]]; then
  echo
  info "After configuring HTTPS reverse proxy, open its HTTPS hostname and complete the first-run setup wizard."
  info "Create the company profile and initial Superadmin account in your browser."
fi
if [[ "$NEW_SETUP_TOKEN" -eq 1 ]]; then
  echo
  warn "Enter this one-time setup token in the browser. Save it securely; it is shown only when generated:"
  echo "$SETUP_TOKEN"
  warn "Do not use the HTTP bootstrap URLs for setup or login. Open LetterVault only through its HTTPS reverse-proxy hostname."
  warn "Keep .env private. It contains the SQL Server database secret and setup token."
fi
echo
echo "Useful commands:"
echo "  docker compose ps"
echo "  docker compose logs -f"
echo "  docker compose restart"
echo "  docker compose down              # keeps data volumes"
echo "  docker compose down -v           # DELETES database and PDF data"
echo
warn "Before setup or staff use: configure HTTPS, restrict the application port, select a production SQL Server edition, and test backup/restore."
