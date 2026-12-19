#!/usr/bin/env bash
# Normalize the PostgreSQL init script so the official PostgreSQL entrypoint,
# which sources *.sh files as the postgres OS user, can read it even when the
# checkout was created under a restrictive umask or archive extraction mode.
set -Eeuo pipefail

SCRIPT_PATH="${1:?Usage: prepare-init-script.sh <path-to-init-script>}"

[[ -f "$SCRIPT_PATH" && ! -L "$SCRIPT_PATH" ]] || {
  echo "PostgreSQL init script must be a regular, non-symlink file: $SCRIPT_PATH" >&2
  exit 1
}

chmod 0644 -- "$SCRIPT_PATH"
MODE="$(stat -c '%a' -- "$SCRIPT_PATH")"
[[ "$MODE" == "644" ]] || {
  echo "Could not set PostgreSQL init script to mode 0644 (actual: $MODE)." >&2
  exit 1
}

echo "PostgreSQL init script permissions verified: $SCRIPT_PATH (0644)"
