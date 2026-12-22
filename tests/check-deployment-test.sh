#!/usr/bin/env bash
# Stub Docker/Git for deterministic read-only inventory scenarios.
set -Eeuo pipefail
root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
mkdir -p "$tmp/bin" "$tmp/checkout"
touch "$tmp/checkout/docker-compose.yml"
printf 'COMPOSE_PROJECT_NAME=lv_custom\n' > "$tmp/checkout/.env"
unset COMPOSE_PROJECT_NAME
cat > "$tmp/bin/git" <<'MOCK'
#!/usr/bin/env bash
case "$*" in
  'rev-parse --is-inside-work-tree') echo true ;;
  'rev-parse --verify HEAD') printf '%040d\n' 1 ;;
  'branch --show-current') echo main ;;
  'status --porcelain'|'status --porcelain --untracked-files=normal') [[ "${SCENARIO:-}" != dirty ]] || echo ' M checkout' ;;
  *) exit 99 ;;
esac
MOCK
cat > "$tmp/bin/docker" <<'MOCK'
#!/usr/bin/env bash
set -eu
# Reject every unlisted command, especially mutating Docker operations.
case "$1 $2" in
  'compose version') echo 'Docker Compose v2'; exit 0 ;;
  'container ls')
    [[ "$SCENARIO" != daemon-error ]] || exit 2
    [[ "$SCENARIO" == absent ]] && exit 0
    echo lettervault
    if [[ "$SCENARIO" != missing-db ]]; then echo lettervault-postgres; fi
    if [[ "$SCENARIO" == legacy ]]; then echo lettervault-sql; fi
    exit 0 ;;
  'container inspect')
    f="$4"; c="$5"
    case "$f" in
      *com.docker.compose.project*)
        if [[ "$SCENARIO" == wrong-project && "$c" == lettervault-postgres ]]; then echo other; else echo lv_custom; fi ;;
      *com.docker.compose.service*) [[ "$c" != lettervault-postgres ]] && echo lettervault || echo postgres ;;
      '{{.Image}}') printf 'sha256:%064d\n' 1 ;;
      *App_Data/letters*) [[ "$SCENARIO" != wrong-mount ]] && echo 'volume lv_custom_lettervault_files' || echo 'bind ' ;;
      *App_Data/branding*) echo 'volume lv_custom_lettervault_branding' ;;
      *var/lib/postgresql*) echo 'volume lv_custom_postgres_data' ;;
      '{{.State.Running}}') [[ "$SCENARIO" != stopped ]] && echo true || echo false ;;
      *) exit 99 ;;
    esac ;;
  'image inspect')
    if [[ "$SCENARIO" == revision ]]; then printf '%040d\n' 1; else echo '<no value>'; fi ;;
  'volume inspect')
    [[ "$SCENARIO" != absent-volume ]] || exit 2
    key="${5#lv_custom_}"
    [[ "$SCENARIO" != wrong-volume-label ]] && echo "lv_custom $key" || echo "other $key" ;;
  'exec lettervault-postgres')
    [[ "$*" == "exec lettervault-postgres psql -X -U postgres -d lettervault -tAc SHOW server_version_num" ]] || exit 99
    [[ "$SCENARIO" != query-error ]] || exit 2
    [[ "$SCENARIO" != wrong-version ]] && echo 180001 || echo 170005 ;;
  *) echo 'Unexpected Docker command' >&2; exit 99 ;;
esac
MOCK
chmod +x "$tmp/bin/"*
cd "$tmp/checkout"
run_case() {
  local scenario="$1" expected="$2" needle="$3" status=0
  SCENARIO="$scenario" PATH="$tmp/bin:$PATH" bash "$root/scripts/check-deployment.sh" > "$tmp/out" 2>&1 || status=$?
  if [[ "$status" != "$expected" ]] || ! grep -Fq "$needle" "$tmp/out"; then
    printf 'FAIL %s (exit %s)\n' "$scenario" "$status"; cat "$tmp/out"; exit 1
  fi
  printf 'PASS %s\n' "$scenario"
}
run_case postgres 0 'NOT deployment clearance'
run_case revision 0 'Image revision label: 0000000000000000000000000000000000000001'
run_case dirty 1 'Checkout contains local changes'
run_case legacy 1 'Legacy SQL Server requires separate'
run_case absent 1 'Application container absent'
run_case missing-db 1 'PostgreSQL container absent'
run_case wrong-project 1 'Database Compose project/service does not match'
run_case wrong-mount 1 'Unexpected lettervault_files mount'
run_case absent-volume 1 'Cannot inspect lettervault_files volume'
run_case wrong-volume-label 1 'Unexpected lettervault_files volume ownership'
run_case stopped 1 'PostgreSQL is not running'
run_case wrong-version 1 'supports PostgreSQL 18 only'
run_case query-error 1 'Could not verify'
run_case daemon-error 1 'Cannot read Docker inventory'
COMPOSE_PROJECT_NAME=other run_case postgres 1 'Compose project differs'
rm .env
run_case postgres 1 'No installed LetterVault Compose file or .env'

# Verify the updater actually invokes the guard before fetching the candidate.
mkdir .git scripts
cp "$root/update.sh" ./update.sh
cp "$root/scripts/check-deployment.sh" scripts/
printf 'COMPOSE_PROJECT_NAME=lv_custom\nLETTERVAULT_QUESTPDF_LICENSE=Community\n' > .env
for scenario in legacy wrong-mount; do
  status=0
  SCENARIO="$scenario" PATH="$tmp/bin:$PATH" bash ./update.sh > "$tmp/out" 2>&1 || status=$?
  [[ "$status" == 1 ]] && grep -Fq 'Deployment inventory check failed. No backup or container change was attempted.' "$tmp/out" && ! grep -Fq 'Fetching the target' "$tmp/out" || {
    printf 'FAIL updater guard: %s\n' "$scenario"; cat "$tmp/out"; exit 1
  }
  printf 'PASS updater guard: %s\n' "$scenario"
done
