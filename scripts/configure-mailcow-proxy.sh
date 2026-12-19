#!/usr/bin/env bash
# Configure LetterVault as a persistent custom HTTPS site in the existing Mailcow Nginx.
# This deliberately reuses Mailcow's public 80/443 listener and ACME client. It does not
# install a second reverse proxy or publish LetterVault on a public interface.
set -Eeuo pipefail

APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
ENV_FILE="$APP_DIR/.env"
DOMAIN="${LETTERVAULT_PUBLIC_HOSTNAME:-}"
MAILCOW_DIR="${LETTERVAULT_MAILCOW_DIR:-}"
NGINX_CONTAINER="${LETTERVAULT_MAILCOW_NGINX_CONTAINER:-}"

info(){ printf '[LetterVault HTTPS] %s\n' "$*"; }
fail(){ printf '[LetterVault HTTPS] ERROR: %s\n' "$*" >&2; exit 1; }
read_env(){
  local key="$1"
  [[ -f "$ENV_FILE" ]] || return 0
  sed -n "s/^\${key}=//p" "$ENV_FILE" | tail -n1
}
set_env(){
  local key="$1" value="$2"
  if grep -q "^\${key}=" "$ENV_FILE"; then
    sed -i "s|^\${key}=.*|\${key}=\${value}|" "$ENV_FILE"
  else
    printf '%s=%s\n' "$key" "$value" >> "$ENV_FILE"
  fi
}
backup_once(){
  local file="$1"
  [[ -e "$file" ]] || return 0
  local backup="${file}.lettervault-backup"
  if [[ ! -e "$backup" ]]; then
    cp -a "$file" "$backup"
    info "Created one-time backup: $backup"
  fi
}

[[ "$EUID" -eq 0 ]] || fail "Run through sudo so the installer can configure the existing Mailcow Nginx and certificate."
[[ -f "$ENV_FILE" ]] || fail "Missing $ENV_FILE. Run install.sh first."
command -v docker >/dev/null 2>&1 || fail "Docker is required."
command -v getent >/dev/null 2>&1 || fail "getent is required for DNS preflight."
command -v openssl >/dev/null 2>&1 || fail "openssl is required for certificate verification."

DOMAIN="${DOMAIN:-$(read_env LETTERVAULT_PUBLIC_HOSTNAME)}"
DOMAIN="${DOMAIN:-letters.jayalakshmi.in}"
[[ "$DOMAIN" =~ ^[A-Za-z0-9.-]+$ && "$DOMAIN" == *.* ]] || fail "Invalid public hostname: $DOMAIN"

DNS_IPV4="$(getent ahostsv4 "$DOMAIN" 2>/dev/null | awk '{print $1}' | sort -u | tr '\n' ' ' | xargs || true)"
[[ -n "$DNS_IPV4" ]] || fail "DNS for $DOMAIN does not resolve to an IPv4 address. Create an A record pointing $DOMAIN to this server's public IPv4 address, wait for DNS propagation, then rerun install.sh or update.sh. No public HTTP service will be exposed as a fallback."

if [[ -z "$NGINX_CONTAINER" ]]; then
  NGINX_CONTAINER="$(docker ps --format '{{.Names}}' | grep -E '(^|-)nginx-mailcow(-|$)' | head -n1 || true)"
fi
[[ -n "$NGINX_CONTAINER" ]] || fail "Could not find the running Mailcow nginx-mailcow container. Set LETTERVAULT_MAILCOW_NGINX_CONTAINER if it has a custom name."

if [[ -z "$MAILCOW_DIR" ]]; then
  MAILCOW_DIR="$(docker inspect -f '{{ index .Config.Labels "com.docker.compose.project.working_dir" }}' "$NGINX_CONTAINER" 2>/dev/null || true)"
fi
[[ -n "$MAILCOW_DIR" && -f "$MAILCOW_DIR/mailcow.conf" ]] || fail "Could not discover Mailcow's mailcow.conf from container labels. Set LETTERVAULT_MAILCOW_DIR to the Mailcow installation directory."
[[ -f "$MAILCOW_DIR/docker-compose.yml" ]] || fail "Mailcow docker-compose.yml was not found in $MAILCOW_DIR."
[[ -L "$MAILCOW_DIR/.env" || -f "$MAILCOW_DIR/.env" ]] || fail "Mailcow Compose environment file .env is missing in $MAILCOW_DIR."

NETWORK_INFO="$(docker inspect -f '{{range $name, $net := .NetworkSettings.Networks}}{{printf "%s|%s " $name $net.IPAddress}}{{end}}' "$NGINX_CONTAINER")"
MAILCOW_NETWORK=""
NGINX_IP=""
for entry in $NETWORK_INFO; do
  network="${entry%%|*}"
  address="${entry#*|}"
  if [[ "$network" == *mailcow* && -n "$address" ]]; then
    MAILCOW_NETWORK="$network"
    NGINX_IP="$address"
    break
  fi
done
[[ -n "$MAILCOW_NETWORK" && -n "$NGINX_IP" ]] || fail "Could not identify the Mailcow Docker bridge network and Nginx container IP."

GATEWAY="$(docker network inspect -f '{{range .IPAM.Config}}{{if .Gateway}}{{.Gateway}}{{end}}{{end}}' "$MAILCOW_NETWORK" | awk '{print $1}')"
[[ "$GATEWAY" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]] || fail "Could not determine the IPv4 gateway for Docker network $MAILCOW_NETWORK."
PORT="$(read_env LETTERVAULT_PORT)"
PORT="${PORT:-3000}"
[[ "$PORT" =~ ^[0-9]+$ ]] || fail "LETTERVAULT_PORT in .env is invalid."

# Mailcow's supported custom-site mechanism persists files in data/conf/nginx/.
NGINX_CONF_DIR="$MAILCOW_DIR/data/conf/nginx"
[[ -d "$NGINX_CONF_DIR" ]] || fail "Mailcow custom Nginx directory not found: $NGINX_CONF_DIR"
MAILCOW_CONF="$MAILCOW_DIR/mailcow.conf"
SNI="$(sed -n 's/^ENABLE_SSL_SNI=//p' "$MAILCOW_CONF" | tail -n1)"
SKIP_LE="$(sed -n 's/^SKIP_LETS_ENCRYPT=//p' "$MAILCOW_CONF" | tail -n1)"
[[ "$SKIP_LE" != "y" ]] || fail "Mailcow has SKIP_LETS_ENCRYPT=y. Enable Mailcow ACME or configure a separately managed certificate before deploying LetterVault HTTPS."

CURRENT_SAN="$(sed -n 's/^ADDITIONAL_SAN=//p' "$MAILCOW_CONF" | tail -n1)"
if ! tr ',' '\n' <<< "$CURRENT_SAN" | grep -Fxq "$DOMAIN"; then
  backup_once "$MAILCOW_CONF"
  if grep -q '^ADDITIONAL_SAN=' "$MAILCOW_CONF"; then
    NEW_SAN="${CURRENT_SAN:+$CURRENT_SAN,}$DOMAIN"
    sed -i "s|^ADDITIONAL_SAN=.*|ADDITIONAL_SAN=$NEW_SAN|" "$MAILCOW_CONF"
  else
    printf '\nADDITIONAL_SAN=%s\n' "$DOMAIN" >> "$MAILCOW_CONF"
  fi
  info "Added $DOMAIN to Mailcow's ACME certificate names."
fi

if [[ "$SNI" == "y" ]]; then
  CERT="$MAILCOW_DIR/data/assets/ssl/$DOMAIN/cert.pem"
  KEY="$MAILCOW_DIR/data/assets/ssl/$DOMAIN/key.pem"
  CERT_IN_CONTAINER="/etc/ssl/mail/$DOMAIN/cert.pem"
  KEY_IN_CONTAINER="/etc/ssl/mail/$DOMAIN/key.pem"
else
  CERT="$MAILCOW_DIR/data/assets/ssl/cert.pem"
  KEY="$MAILCOW_DIR/data/assets/ssl/key.pem"
  CERT_IN_CONTAINER="/etc/ssl/mail/cert.pem"
  KEY_IN_CONTAINER="/etc/ssl/mail/key.pem"
fi

certificate_is_valid(){
  [[ -s "$CERT" && -s "$KEY" ]] || return 1
  openssl x509 -in "$CERT" -noout -checkend 86400 >/dev/null 2>&1 || return 1
  openssl x509 -in "$CERT" -noout -ext subjectAltName 2>/dev/null | grep -Fq "DNS:$DOMAIN"
}

if ! certificate_is_valid; then
  info "Requesting/refreshing the Mailcow ACME certificate for $DOMAIN..."
  (cd "$MAILCOW_DIR" && docker compose up -d acme-mailcow)
  CERT_READY=0
  for attempt in $(seq 1 120); do
    if certificate_is_valid; then CERT_READY=1; break; fi
    sleep 5
  done
  if [[ "$CERT_READY" -ne 1 ]]; then
    (cd "$MAILCOW_DIR" && docker compose logs --tail=80 acme-mailcow) || true
    fail "Mailcow has not issued a valid certificate for $DOMAIN. Verify public DNS, inbound TCP 80/443, and Mailcow ACME logs; then rerun install.sh or update.sh."
  fi
fi

NGINX_CONF="$NGINX_CONF_DIR/lettervault.conf"
backup_once "$NGINX_CONF"
TMP_CONF="$(mktemp)"
cat > "$TMP_CONF" <<NGINX
# Managed by LetterVault install.sh/update.sh. Do not edit manually.
server {
    server_tokens off;
    root /web;
    client_max_body_size 50m;
    include /etc/nginx/conf.d/listen_plain.active;
    include /etc/nginx/conf.d/listen_ssl.active;
    server_name $DOMAIN;

    ssl_certificate $CERT_IN_CONTAINER;
    ssl_certificate_key $KEY_IN_CONTAINER;
    ssl_protocols TLSv1.2 TLSv1.3;

    location ^~ /.well-known/acme-challenge/ {
        default_type "text/plain";
        allow all;
    }

    location / {
        if (\$scheme = http) {
            return 301 https://\$host\$request_uri;
        }
        proxy_pass http://$GATEWAY:$PORT;
        proxy_http_version 1.1;
        proxy_set_header Host \$http_host;
        proxy_set_header X-Real-IP \$remote_addr;
        proxy_set_header X-Forwarded-For \$proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto \$scheme;
        proxy_read_timeout 300s;
        proxy_send_timeout 300s;
    }
}
NGINX
install -o root -g root -m 0644 "$TMP_CONF" "$NGINX_CONF"
rm -f "$TMP_CONF"

# Restrict the app listener to Mailcow's private bridge gateway, never 0.0.0.0.
set_env LETTERVAULT_BIND_ADDRESS "$GATEWAY"
set_env LETTERVAULT_TRUSTED_PROXY "$NGINX_IP"
set_env LETTERVAULT_PUBLIC_HOSTNAME "$DOMAIN"
set_env LETTERVAULT_MAILCOW_DIR "$MAILCOW_DIR"
chmod 600 "$ENV_FILE"

if ! (cd "$MAILCOW_DIR" && docker compose exec -T nginx-mailcow nginx -t); then
  if [[ -f "${NGINX_CONF}.lettervault-backup" ]]; then
    cp -a "${NGINX_CONF}.lettervault-backup" "$NGINX_CONF"
  else
    rm -f "$NGINX_CONF"
  fi
  fail "Mailcow Nginx rejected the LetterVault virtual host. Previous custom-site configuration was restored where available."
fi
(cd "$MAILCOW_DIR" && docker compose restart nginx-mailcow)

info "HTTPS virtual host configured: https://$DOMAIN"
info "Mailcow network: $MAILCOW_NETWORK; private gateway: $GATEWAY; trusted Nginx IP: $NGINX_IP"
info "LetterVault will bind only to $GATEWAY:$PORT, not to a public interface."
