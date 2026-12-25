#!/usr/bin/env bash
# A fake Docker executable models inventories only; no daemon or real project.
set -Eeuo pipefail
root="$(mktemp -d)"
trap 'rm -rf "$root"' EXIT
repo="$(cd -- "$(dirname -- "$0")/.." && pwd)"
mkdir -p "$root/lettervault" "$root/bin"
cp "$repo/reinstall.sh" "$root/lettervault/"
touch "$root/lettervault/docker-compose.yml"
cat > "$root/lettervault/install.sh" <<'INSTALL'
#!/usr/bin/env bash
set -eu
test ! -e .env
echo install >> "$LOG"
INSTALL
cat > "$root/bin/docker" <<'MOCK'
#!/usr/bin/env bash
set -eu
case "$*" in
  "info"|"compose version") exit 0 ;;
  *"config --services") printf 'postgres\nlettervault\n'; exit 0 ;;
  *"config --format json") echo '{"name":"lettervault","volumes":{"postgres_data":{"name":"lettervault_postgres_data"},"lettervault_files":{"name":"lettervault_lettervault_files"},"lettervault_branding":{"name":"lettervault_lettervault_branding"}}}'; exit 0 ;;
  *"config --volumes") printf 'postgres_data\nlettervault_files\nlettervault_branding\n'; exit 0 ;;
  *" down")
    printf 'down\n' >> "$LOG"; : > "$CONTAINERS_FILE"; exit 0 ;;
  "container ls"*)
    [[ "$MODE" != inventory_error ]] || exit 1
    cat "$CONTAINERS_FILE"; exit 0 ;;
  "volume ls"*) cat "$VOLUMES_FILE"; exit 0 ;;
  "container inspect"*) printf '%s\n' 'lettervault lettervault'; exit 0 ;;
  "volume inspect"*)
    [[ "$MODE" != foreign ]] || { echo 'other postgres_data'; exit 0; }
    echo "lettervault postgres_data"; exit 0 ;;
  "volume rm lettervault_postgres_data")
    echo remove >> "$LOG"; [[ "$MODE" != delete_error ]] || exit 1
    : > "$VOLUMES_FILE"; exit 0 ;;
  *) echo "Unexpected docker operation: $*" >&2; exit 99 ;;
esac
MOCK
chmod +x "$root/bin/docker"
export PATH="$root/bin:$PATH"
export LOG="$root/actions" CONTAINERS_FILE="$root/containers" VOLUMES_FILE="$root/volumes"
run_case(){
  export MODE="$1"; local confirmation="$2"
  : > "$LOG"; echo lettervault > "$CONTAINERS_FILE"; echo lettervault_postgres_data > "$VOLUMES_FILE"
  printf 'LETTERVAULT_PORT=3000\n' > "$root/lettervault/.env"
  if printf '%s\n' "$confirmation" | bash "$root/lettervault/reinstall.sh" > "$root/out" 2>&1; then result=0; else result=$?; fi
}
run_case cancel NO
[[ "$result" == 0 && ! -s "$LOG" && -f "$root/lettervault/.env" ]]
run_case foreign "ERASE LETTERVAULT DATA"
[[ "$result" != 0 && ! -s "$LOG" && -f "$root/lettervault/.env" ]]
run_case inventory_error "ERASE LETTERVAULT DATA"
[[ "$result" != 0 && ! -s "$LOG" && -f "$root/lettervault/.env" ]]
run_case delete_error "ERASE LETTERVAULT DATA"
[[ "$result" != 0 && -f "$root/lettervault/.env" ]]
! grep -Fxq install "$LOG"
run_case success "ERASE LETTERVAULT DATA"
[[ "$result" == 0 && ! -e "$root/lettervault/.env" ]]
[[ "$(cat "$LOG")" == $'down\nremove\ninstall' ]]
echo "Reinstall scope, cancellation, failure, and fresh no-backup handoff passed."
