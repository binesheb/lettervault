#!/usr/bin/env bash
set -Eeuo pipefail
APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$APP_DIR"
fail(){ printf '[LetterVault Load Test] ERROR: %s\n' "$*" >&2; exit 1; }
command -v k6 >/dev/null 2>&1 || fail "Install k6 before running this test."
[[ "${LETTERVAULT_LOAD_TEST_CONFIRM:-}" == "DISPOSABLE_STAGING" ]] || fail "Set LETTERVAULT_LOAD_TEST_CONFIRM=DISPOSABLE_STAGING. Never run this against production."
: "${BASE_URL:?Set BASE_URL to the staging URL}"
: "${LETTERVAULT_USERNAME:?Set LETTERVAULT_USERNAME}"
: "${LETTERVAULT_PASSWORD:?Set LETTERVAULT_PASSWORD}"
: "${LETTERVAULT_SHOWROOM:?Set an active showroom assigned to the test account}"
: "${LETTERVAULT_DEPARTMENT:?Set an active department assigned to the test account}"
k6 run tests/load/lettervault.js
