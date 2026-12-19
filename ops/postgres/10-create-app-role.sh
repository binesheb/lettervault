#!/usr/bin/env bash
# Runs only when PostgreSQL initialises an empty data directory.
# IMPORTANT: docker-entrypoint.sh SOURCES this file as the postgres OS user.
# Keep this file readable by that user (Git mode 100644 / filesystem mode 0644).
set -Eeuo pipefail
: "${LETTERVAULT_DB_PASSWORD:?LETTERVAULT_DB_PASSWORD is required}"
psql --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
  --set=app_password="$LETTERVAULT_DB_PASSWORD" <<'SQL'
CREATE ROLE lettervault_app LOGIN PASSWORD :'app_password';
ALTER DATABASE lettervault OWNER TO lettervault_app;
ALTER SCHEMA public OWNER TO lettervault_app;
GRANT CONNECT, TEMPORARY ON DATABASE lettervault TO lettervault_app;
SQL
