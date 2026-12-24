#!/usr/bin/env bash
set -euo pipefail
docker compose config -q
trap 'docker compose down -v --remove-orphans' EXIT
docker compose up -d --build
APP_ROLE_SUPERUSER=""
for attempt in $(seq 1 30); do
  APP_ROLE_SUPERUSER="$(docker compose exec -T postgres psql -U postgres -d lettervault -tAc "SELECT rolsuper FROM pg_roles WHERE rolname='lettervault_app'" 2>/dev/null | tr -d '[:space:]' || true)"
  [[ "$APP_ROLE_SUPERUSER" == "f" ]] && break
  sleep 1
done
[[ "$APP_ROLE_SUPERUSER" == "f" ]] || { docker compose logs --tail=100 postgres lettervault; echo "PostgreSQL application role is missing or is a superuser."; exit 1; }
CAP_DROP="$(docker inspect --format '{{json .HostConfig.CapDrop}}' lettervault)"
SECURITY_OPT="$(docker inspect --format '{{json .HostConfig.SecurityOpt}}' lettervault)"
[[ "$CAP_DROP" == '["ALL"]' ]] || { echo "Application container capabilities were not fully dropped: $CAP_DROP"; exit 1; }
[[ "$SECURITY_OPT" == *"no-new-privileges:true"* ]] || { echo "no-new-privileges is not enabled: $SECURITY_OPT"; exit 1; }
echo "Verified app container drops all Linux capabilities and enables no-new-privileges."
APP_USER="$(docker inspect --format '{{.Config.User}}' lettervault)"
[[ "$APP_USER" == "1654" || "$APP_USER" == "1654:1654" ]] || { echo "Application container is not running as the non-root UID 1654: $APP_USER"; exit 1; }
docker compose exec -T lettervault sh -ec 'test -w /app/App_Data/letters && test -w /app/App_Data/branding' || { echo "Non-root application user cannot write to persistent volumes."; exit 1; }
echo "Verified non-root application identity and persistent-volume write access."
docker compose run --rm --no-deps --cap-add CHOWN --user 0 --entrypoint /bin/sh lettervault -ec 'mkdir -p /app/App_Data/letters /app/App_Data/branding && chown -R "${APP_UID:-1654}:${APP_UID:-1654}" /app/App_Data/letters /app/App_Data/branding'
docker compose exec -T lettervault sh -ec 'test -w /app/App_Data/letters && test -w /app/App_Data/branding'
echo "Verified installer/updater non-root volume ownership repair command."
PUBLISHED_APP_PORT="$(docker compose port lettervault 8080)"
[[ "$PUBLISHED_APP_PORT" == 127.0.0.1:* ]] || { echo "Application port is not loopback-only: $PUBLISHED_APP_PORT"; exit 1; }
echo "Verified loopback-only application binding: $PUBLISHED_APP_PORT"
BASE=http://127.0.0.1:31888
READY=0
for attempt in $(seq 1 90); do
  if [[ "$(curl --silent --output /dev/null --write-out '%{http_code}' "$BASE/Setup")" == "200" ]]; then
    READY=1
    break
  fi
  if ! docker compose ps --status running --services | grep -qx lettervault; then
    docker compose logs --tail=100 lettervault postgres
    exit 1
  fi
  sleep 2
done
if [[ "$READY" -ne 1 ]]; then
  docker compose logs --tail=100 lettervault postgres
  echo "LetterVault first-run setup endpoint did not become ready."
  exit 1
fi

MIGRATION_COUNT="$(docker compose exec -T postgres psql -U postgres -d lettervault -tAc "SELECT count(*) FROM \"__EFMigrationsHistory\"" | tr -d '[:space:]')"
[[ "$MIGRATION_COUNT" == "2" ]] || { docker compose logs --tail=100 lettervault postgres; echo "Expected baseline and showroom address migrations."; exit 1; }
TABLE_COUNT="$(docker compose exec -T postgres psql -U postgres -d lettervault -tAc "SELECT count(*) FROM pg_tables WHERE schemaname='public' AND tablename IN ('Users','Letters','Departments','Showrooms','Roles','LetterHeads','AuditLogs','SetupStates','LetterReferenceCounters','Counters','UserDepartments','UserShowrooms')" | tr -d '[:space:]')"
[[ "$TABLE_COUNT" == "12" ]] || { echo "PostgreSQL schema is incomplete: $TABLE_COUNT tables found."; exit 1; }
PLACEHOLDER_COLUMN_COUNT="$(docker compose exec -T postgres psql -U postgres -d lettervault -tAc "SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name='LetterHeads' AND column_name='PlaceholderLayoutJson'" | tr -d '[:space:]')"
[[ "$PLACEHOLDER_COLUMN_COUNT" == "1" ]] || { echo "Letterhead placeholder layout column is missing."; exit 1; }

# Simulate a populated database created by the previous single-migration release.
# Startup must add the new address columns without replacing existing showroom data,
# and repair the older missing semantic-layout column.
docker compose exec -T postgres psql -v ON_ERROR_STOP=1 -U postgres -d lettervault <<'SQL'
INSERT INTO "Showrooms" ("Id", "Name", "Address", "State", "IsActive", "CreatedDate") VALUES (-1, 'Legacy CI showroom', 'Original legacy address', 'Kerala', true, now());
ALTER TABLE "Showrooms" DROP COLUMN "AddressLine2", DROP COLUMN "PinCode", DROP COLUMN "Website";
DELETE FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261222000000_ShowroomAddressFields';
SQL
docker compose exec -T postgres psql -U postgres -d lettervault -c 'ALTER TABLE "LetterHeads" DROP COLUMN "PlaceholderLayoutJson";'
docker compose restart lettervault
UPGRADE_READY=0
for attempt in $(seq 1 45); do
  if [[ "$(curl --silent --output /dev/null --write-out '%{http_code}' "http://127.0.0.1:31888/Setup")" == "200" ]]; then
    UPGRADE_READY=1
    break
  fi
  sleep 2
done
[[ "$UPGRADE_READY" == "1" ]] || { docker compose logs --tail=100 lettervault postgres; echo "Existing PostgreSQL schema upgrade did not become ready."; exit 1; }
LEGACY_ADDRESS="$(docker compose exec -T postgres psql -U postgres -d lettervault -tAc 'SELECT "Address" FROM "Showrooms" WHERE "Id" = -1 AND "AddressLine2" IS NULL AND "PinCode" IS NULL AND "Website" IS NULL')"
[[ "$LEGACY_ADDRESS" == "Original legacy address" ]] || { echo "Existing showroom address was lost during migration."; exit 1; }
docker compose exec -T postgres psql -U postgres -d lettervault -c 'DELETE FROM "Showrooms" WHERE "Id" = -1;'
UPGRADED_LAYOUT_COUNT="$(docker compose exec -T postgres psql -U postgres -d lettervault -tAc "SELECT count(*) FROM \"LetterHeads\" WHERE jsonb_array_length(\"PlaceholderLayoutJson\"::jsonb -> 'Elements') > 0" | tr -d '[:space:]')"
[[ "$UPGRADED_LAYOUT_COUNT" -ge "1" ]] || { echo "Existing letterhead rows were not backfilled with semantic placeholders."; exit 1; }

COOKIE_JAR="$(mktemp)"
SETUP_HTML="$(mktemp)"
LOGIN_HTML="$(mktemp)"
AUTH_HEADERS="$(mktemp)"
ORG_HTML="$(mktemp)"
SETUP_RESULT="$(mktemp)"
SETUP_RESULT2="$(mktemp)"
USERS_HTML="$(mktemp)"
READER_LOGIN_HTML="$(mktemp)"
READER_COOKIE_JAR="$(mktemp)"
ARCHIVER_COOKIE_JAR="$(mktemp)"
ARCHIVER_LOGIN_HTML="$(mktemp)"
DETAILS_HTML="$(mktemp)"
LETTERS_HTML="$(mktemp)"
LETTER_CREATE_HTML="$(mktemp)"
LETTER_DETAILS_HTML="$(mktemp)"
PDF_FILE="$(mktemp)"
CONCURRENT_DIR="$(mktemp -d)"
LETTERHEAD_HTML="$(mktemp)"
LETTERHEAD_PNG="$(mktemp --suffix=.png)"
LETTERHEAD_PNG2="$(mktemp --suffix=.png)"
PDF_AFTER_FILE="$(mktemp)"
trap 'status=$?; if [[ "$status" -ne 0 ]]; then echo "Smoke test failed; application and database logs follow."; docker compose logs --tail=180 lettervault postgres || true; fi; rm -f "$COOKIE_JAR" "$SETUP_HTML" "$LOGIN_HTML" "$AUTH_HEADERS" "$ORG_HTML" "$SETUP_RESULT" "$SETUP_RESULT2" "$USERS_HTML" "$READER_LOGIN_HTML" "$READER_COOKIE_JAR" "$ARCHIVER_COOKIE_JAR" "$ARCHIVER_LOGIN_HTML" "$DETAILS_HTML" "$LETTERS_HTML" "$LETTER_CREATE_HTML" "$LETTER_DETAILS_HTML" "$PDF_FILE" "$LETTERHEAD_HTML" "$LETTERHEAD_PNG" "$LETTERHEAD_PNG2" "$PDF_AFTER_FILE"; rm -rf "$CONCURRENT_DIR"; docker compose down -v --remove-orphans' EXIT

curl --silent --show-error --fail --cookie-jar "$COOKIE_JAR" "$BASE/Setup" -o "$SETUP_HTML"
SETUP_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$SETUP_HTML" | head -n1)"
[[ -n "$SETUP_TOKEN" ]] || { echo "Setup anti-forgery token missing."; exit 1; }

INVALID_SETUP_STATUS="$(curl --silent --show-error --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" --output "$SETUP_RESULT" --write-out '%{http_code}' \
  --data-urlencode "__RequestVerificationToken=$SETUP_TOKEN" \
  --data-urlencode "setupToken=incorrect-token" \
  --data-urlencode "companyName=LetterVault CI" \
  --data-urlencode "username=ciadmin" \
  --data-urlencode "password=CiAdminPassword123!Aa" \
  --data-urlencode "confirmPassword=CiAdminPassword123!Aa" \
  "$BASE/Setup")"
[[ "$INVALID_SETUP_STATUS" == "200" ]] || { echo "Invalid setup token should be rejected with validation (HTTP $INVALID_SETUP_STATUS)."; exit 1; }
grep -q "Enter the one-time setup token printed by the installer" "$SETUP_RESULT" || { echo "Invalid setup token was not reported to the user."; exit 1; }

curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" \
  --write-out '%{http_code}' \
  --data-urlencode "__RequestVerificationToken=$SETUP_TOKEN" \
  --data-urlencode "setupToken=CiFirstRunSetupToken_ChangeMe_2026" \
  --data-urlencode "companyName=LetterVault CI" \
  --data-urlencode "username=ciadmin" \
  --data-urlencode "password=CiAdminPassword123!Aa" \
  --data-urlencode "confirmPassword=CiAdminPassword123!Aa" \
  "$BASE/Setup" -o "$SETUP_RESULT" > "$CONCURRENT_DIR/setup-status-1" &
SETUP_PID_1=$!
curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" \
  --write-out '%{http_code}' \
  --data-urlencode "__RequestVerificationToken=$SETUP_TOKEN" \
  --data-urlencode "setupToken=CiFirstRunSetupToken_ChangeMe_2026" \
  --data-urlencode "companyName=LetterVault CI" \
  --data-urlencode "username=ciadmin" \
  --data-urlencode "password=CiAdminPassword123!Aa" \
  --data-urlencode "confirmPassword=CiAdminPassword123!Aa" \
  "$BASE/Setup" -o "$SETUP_RESULT2" > "$CONCURRENT_DIR/setup-status-2" &
SETUP_PID_2=$!
wait "$SETUP_PID_1" || { echo "First concurrent setup request failed."; exit 1; }
wait "$SETUP_PID_2" || { echo "Second concurrent setup request failed."; exit 1; }
SETUP_STATUS_1="$(cat "$CONCURRENT_DIR/setup-status-1")"
SETUP_STATUS_2="$(cat "$CONCURRENT_DIR/setup-status-2")"
[[ "$SETUP_STATUS_1" == "200" && "$SETUP_STATUS_2" == "200" ]] || { echo "Concurrent setup requests did not both finish cleanly: $SETUP_STATUS_1 / $SETUP_STATUS_2"; exit 1; }
for result_file in "$SETUP_RESULT" "$SETUP_RESULT2"; do
  if grep -q "Setup could not be completed\|Complete setup" "$result_file"; then
    echo "A concurrent setup request returned the setup form unexpectedly:"
    sed -n '1,220p' "$result_file"
    docker compose logs --tail=160 lettervault postgres
    exit 1
  fi
done
echo "Concurrent first-run setup requests completed without duplicate account creation."

LOGIN_STATUS="$(curl --silent --show-error --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" --output "$LOGIN_HTML" --write-out '%{http_code} %{url_effective}' "$BASE/Account/Login")"
echo "Login page response: $LOGIN_STATUS"
LOGIN_TOKEN="$(python3 - "$LOGIN_HTML" <<'PY'
import sys
from html.parser import HTMLParser
class TokenParser(HTMLParser):
    token = ""
    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if tag == "input" and a.get("name") == "__RequestVerificationToken":
            self.token = a.get("value", "")
parser = TokenParser()
parser.feed(open(sys.argv[1], encoding="utf-8").read())
print(parser.token)
PY
)"
[[ -n "$LOGIN_TOKEN" ]] || { echo "Login anti-forgery token missing after setup."; sed -n '1,160p' "$LOGIN_HTML"; exit 1; }

curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" --dump-header "$AUTH_HEADERS" \
  --data-urlencode "__RequestVerificationToken=$LOGIN_TOKEN" \
  --data-urlencode "username=ciadmin" \
  --data-urlencode "password=CiAdminPassword123!Aa" \
  "$BASE/Account/Login" -o /dev/null
python3 - "$AUTH_HEADERS" <<'PY'
import sys
from http.cookies import SimpleCookie

headers = open(sys.argv[1], encoding="utf-8").read()
for line in headers.splitlines():
    if not line.lower().startswith("set-cookie:"):
        continue
    cookie = SimpleCookie()
    cookie.load(line.split(":", 1)[1].strip())
    if "LetterVault.Auth" not in cookie:
        continue
    auth = cookie["LetterVault.Auth"]
    assert auth["secure"], "Authentication cookie is missing Secure."
    assert auth["httponly"], "Authentication cookie is missing HttpOnly."
    assert auth["samesite"].lower() == "lax", "Authentication cookie SameSite is not Lax."
    print("Authentication cookie Secure, HttpOnly and SameSite=Lax attributes verified.")
    break
else:
    raise SystemExit("Authentication cookie was not set by successful login.")
PY
# Exercise the actual master-artwork upload contract and PDF background-image path.
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Admin/Letterhead" -o "$LETTERHEAD_HTML"
LETTERHEAD_TOKEN="$(python3 - "$LETTERHEAD_HTML" <<'PY'
import sys
from html.parser import HTMLParser
class TokenParser(HTMLParser):
    token = ""
    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if tag == "input" and attrs.get("name") == "__RequestVerificationToken":
            self.token = attrs.get("value", "")
parser = TokenParser()
parser.feed(open(sys.argv[1], encoding="utf-8").read())
print(parser.token)
PY
)"
[[ -n "$LETTERHEAD_TOKEN" ]] || { echo "Letterhead Studio anti-forgery token missing."; exit 1; }
python3 - "$LETTERHEAD_PNG" <<'PY'
import struct, sys, zlib
width, height = 2480, 3508
def chunk(kind, data):
    return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xffffffff)
rows = []
for y in range(height):
    if y < 420:
        pixel = bytes((194, 24, 38))
    elif y == 3250:
        pixel = bytes((198, 155, 82))
    else:
        pixel = bytes((255, 255, 255))
    rows.append(b"\x00" + pixel * width)
raw = b"".join(rows)
png = b"\x89PNG\r\n\x1a\n"
png += chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
png += chunk(b"IDAT", zlib.compress(raw, 9))
png += chunk(b"IEND", b"")
open(sys.argv[1], "wb").write(png)
PY
curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --form-string "__RequestVerificationToken=$LETTERHEAD_TOKEN" \
  --form "artwork=@$LETTERHEAD_PNG;type=image/png" \
  "$BASE/Admin/UploadLetterheadArtwork" -o /dev/null
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Admin/LetterheadArtwork" -o /dev/null
echo "A4 master artwork upload and authenticated asset retrieval verified."
CONTENT_IMAGE_RESPONSE="$(curl --silent --show-error --fail --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  -H "RequestVerificationToken: $LETTERHEAD_TOKEN" \
  --form "upload=@$LETTERHEAD_PNG;type=image/png" \
  "$BASE/Letters/UploadContentImage")"
CONTENT_IMAGE_URL="$(python3 -c 'import json,sys; print(json.load(sys.stdin)["url"])' <<<"$CONTENT_IMAGE_RESPONSE")"
[[ "$CONTENT_IMAGE_URL" == /Letters/ContentImage/*.png ]] || { echo "Image upload returned an invalid private image URL: $CONTENT_IMAGE_URL"; exit 1; }
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE$CONTENT_IMAGE_URL" -o "$PDF_AFTER_FILE"
cmp -s "$LETTERHEAD_PNG" "$PDF_AFTER_FILE" || { echo "Stored correspondence image did not round-trip byte-for-byte."; exit 1; }
echo "Private correspondence image upload, authenticated retrieval and persistent storage verified."

# Reproduce the installed configuration that hid all showroom placeholders.
# New previews and approval snapshots must repair it without rewriting legacy PDFs.
docker compose exec -T postgres psql -X -v ON_ERROR_STOP=1 -U postgres -d lettervault <<'SQL'
UPDATE "LetterHeads"
SET "PlaceholderLayoutJson" = jsonb_set("PlaceholderLayoutJson"::jsonb, '{Elements}',
    (SELECT jsonb_agg(CASE WHEN element->>'Binding' LIKE 'showroom.%'
        THEN jsonb_set(element, '{Visible}', 'false'::jsonb)
        ELSE element END ORDER BY position)
     FROM jsonb_array_elements("PlaceholderLayoutJson"::jsonb->'Elements') WITH ORDINALITY AS entries(element, position)))::text
WHERE "IsActive";
SQL
HIDDEN_SHOWROOM_COUNT="$(docker compose exec -T postgres psql -U postgres -d lettervault -tAc "SELECT count(*) FROM \"LetterHeads\" CROSS JOIN LATERAL jsonb_array_elements(\"PlaceholderLayoutJson\"::jsonb->'Elements') AS e(element) WHERE \"IsActive\" AND element->>'Binding' LIKE 'showroom.%' AND element->>'Visible' = 'false'" | tr -d '[:space:]')"
[[ "$HIDDEN_SHOWROOM_COUNT" =~ ^[1-9][0-9]*$ ]] || { echo "Could not reproduce hidden showroom configuration."; exit 1; }
echo "Reproduced hidden showroom configuration; subsequent preview and PDF assertions verify automatic repair."

ORG_STATUS="$(curl --silent --output "$ORG_HTML" --write-out '%{http_code}' --cookie "$COOKIE_JAR" "$BASE/Admin/Organization")"
[[ "$ORG_STATUS" == "200" ]] || { echo "Superadmin cannot access organization setup (HTTP $ORG_STATUS)."; cat "$ORG_HTML"; exit 1; }
grep -q "Roles &amp; module permissions" "$ORG_HTML" || { echo "Superadmin role permission editor missing."; exit 1; }
LETTERS_STATUS="$(curl --silent --output "$LETTERS_HTML" --write-out '%{http_code}' --cookie "$COOKIE_JAR" "$BASE/Letters")"
[[ "$LETTERS_STATUS" == "200" ]] || { echo "Superadmin cannot open correspondence list (HTTP $LETTERS_STATUS)."; exit 1; }

ORG_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$ORG_HTML" | head -n1)"
[[ -n "$ORG_TOKEN" ]] || { echo "Organization anti-forgery token missing."; exit 1; }
curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$ORG_TOKEN" \
  --data-urlencode "name=CI Scoped Viewer" \
  --data-urlencode "permissionProfile=Custom" \
  --data-urlencode "permissions=letters.view" \
  --data-urlencode "permissions=letters.pdf" \
  "$BASE/Admin/SaveRole" -o /dev/null
curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$ORG_TOKEN" \
  --data-urlencode "name=CI Scoped Creator Archivist" \
  --data-urlencode "permissionProfile=Custom" \
  --data-urlencode "permissions=letters.view" \
  --data-urlencode "permissions=letters.create" \
  --data-urlencode "permissions=letters.edit" \
  --data-urlencode "permissions=letters.pdf" \
  --data-urlencode "permissions=letters.archive" \
  --data-urlencode "permissions=letters.approve" \
  --data-urlencode "permissions=users.manage" \
  "$BASE/Admin/SaveRole" -o /dev/null
curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$ORG_TOKEN" \
  --data-urlencode "name=CI Test Showroom" \
  --data-urlencode "location=CI" \
  --data-urlencode "shortCode=CITEST" \
  --data-urlencode "address=CI Test Address" \
  --data-urlencode "addressLine2=CI Test Locality" \
  --data-urlencode "pinCode=682028" \
  --data-urlencode "email=ci@example.com" \
  --data-urlencode "website=www.example.com" \
  --data-urlencode "state=Kerala" \
  --data-urlencode "gstin=" \
  --data-urlencode "phone=0000000000" \
  "$BASE/Admin/SaveShowroom" -o /dev/null

curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$ORG_TOKEN" \
  --data-urlencode "name=CI Other Department" \
  --data-urlencode "shortCode=CIOD" \
  "$BASE/Admin/SaveDepartment" -o /dev/null

curl --silent --show-error --fail --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" "$BASE/Letters/Create" -o "$LETTER_CREATE_HTML"
LETTER_CREATE_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$LETTER_CREATE_HTML" | head -n1)"
[[ -n "$LETTER_CREATE_TOKEN" ]] || { echo "Letter creation anti-forgery token missing."; exit 1; }
grep -q "LetterVault CI" "$LETTER_CREATE_HTML" || { echo "Configured company identity is missing from letter preview."; exit 1; }
grep -q 'data-address="CI Test Address"' "$LETTER_CREATE_HTML" || { echo "Showroom address is missing from the letter preview data."; exit 1; }
grep -q 'data-phone="0000000000"' "$LETTER_CREATE_HTML" || { echo "Showroom phone is missing from the letter preview data."; exit 1; }
grep -q 'data-address-line2="CI Test Locality"' "$LETTER_CREATE_HTML"
grep -q 'data-pin-code="682028"' "$LETTER_CREATE_HTML"
grep -q 'data-website="www.example.com"' "$LETTER_CREATE_HTML"
grep -q 'data-placeholder-binding="showroom.addressBlock"' "$LETTER_CREATE_HTML"
grep -q "a4-letterhead-layer" "$LETTER_CREATE_HTML" || { echo "Create page is missing the shared A4 letterhead layer."; exit 1; }
grep -q 'data-placeholder-binding="showroom.addressBlock"' "$LETTER_CREATE_HTML" || { echo "Create page is missing dynamic showroom placeholders."; exit 1; }

EXPECTED_REFERENCE="JSPL/CITEST/ADM/2026-27/000001"
submit_letter() {
  local letter_id="$1"
  curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Details/$letter_id" -o "$LETTER_DETAILS_HTML"
  local submit_token
  submit_token="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$LETTER_DETAILS_HTML" | head -n1)"
  [[ -n "$submit_token" ]] || { echo "Submit anti-forgery token missing for letter $letter_id."; exit 1; }
  curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
    --data-urlencode "__RequestVerificationToken=$submit_token" --data-urlencode "id=$letter_id" \
    "$BASE/Letters/SubmitForApproval" -o "$LETTER_DETAILS_HTML"
}
approve_letter() {
  local letter_id="$1"
  curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Details/$letter_id" -o "$LETTER_DETAILS_HTML"
  local approve_token
  approve_token="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$LETTER_DETAILS_HTML" | head -n1)"
  [[ -n "$approve_token" ]] || { echo "Approval anti-forgery token missing for letter $letter_id."; exit 1; }
  curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
    --data-urlencode "__RequestVerificationToken=$approve_token" --data-urlencode "id=$letter_id" \
    "$BASE/Letters/Approve" -o "$LETTER_DETAILS_HTML"
}

LETTER_DETAILS_URL="$(curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --write-out '%{url_effective}' \
  --data-urlencode "__RequestVerificationToken=$LETTER_CREATE_TOKEN" \
  --data-urlencode "LetterDate=2026-12-13" \
  --data-urlencode "Showroom=CI Test Showroom" \
  --data-urlencode "Department=Administration" \
  --data-urlencode "Subject=CI Reference and PDF Test" \
  --data-urlencode "ContentHtml=<p>CI test body</p><p><img src=\"$CONTENT_IMAGE_URL\" alt=\"Uploaded CI image\" /></p>" \
  "$BASE/Letters/Create" -o "$LETTER_DETAILS_HTML")"
[[ "$LETTER_DETAILS_URL" == */Letters/Details/* ]] || { echo "Letter create did not reach Details: $LETTER_DETAILS_URL"; cat "$LETTER_DETAILS_HTML"; exit 1; }
LETTER_ID="${LETTER_DETAILS_URL##*/}"
grep -q "Draft" "$LETTER_DETAILS_HTML" || { echo "New letter was not saved as Draft."; exit 1; }
grep -q "Reference number not yet assigned" "$LETTER_DETAILS_HTML" || { echo "Draft unexpectedly received a reference number."; exit 1; }
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Edit/$LETTER_ID" -o "$LETTER_DETAILS_HTML"
grep -q "a4-letterhead-layer" "$LETTER_DETAILS_HTML" || { echo "Edit page is missing the shared A4 letterhead layer."; exit 1; }
grep -q 'data-placeholder-binding="showroom.addressBlock"' "$LETTER_DETAILS_HTML" || { echo "Edit page is missing dynamic showroom placeholders."; exit 1; }
submit_letter "$LETTER_ID"
grep -q "Pending Approval" "$LETTER_DETAILS_HTML" || { echo "Letter did not enter Pending Approval."; exit 1; }
grep -q "a4-letterhead-layer" "$LETTER_DETAILS_HTML" || { echo "Approval review is missing the shared A4 letterhead preview."; exit 1; }
approve_letter "$LETTER_ID"
grep -q "$EXPECTED_REFERENCE" "$LETTER_DETAILS_HTML" || { echo "Expected reference $EXPECTED_REFERENCE missing after approval."; cat "$LETTER_DETAILS_HTML"; exit 1; }
grep -q "PreviewPdf" "$LETTER_DETAILS_HTML" || { echo "Issued letter details do not embed the pinned PDF preview."; exit 1; }

PDF_STATUS="$(curl --silent --show-error --output "$PDF_FILE" --write-out '%{http_code}' --cookie "$COOKIE_JAR" "$BASE/Letters/Pdf/$LETTER_ID")"
[[ "$PDF_STATUS" == "200" ]] || { echo "PDF download failed with HTTP $PDF_STATUS."; exit 1; }
[[ "$(head -c 4 "$PDF_FILE")" == "%PDF" ]] || { echo "Generated PDF does not have a valid PDF signature."; exit 1; }
PDF_INFO="$(pdfinfo "$PDF_FILE")"
grep -Eq '^Page size: +595([.][0-9]+)? x 84[0-2]([.][0-9]+)? pts \(A4\)' <<<"$PDF_INFO" || { echo "Generated PDF is not A4 portrait: $PDF_INFO"; exit 1; }
PDF_PAGE_COUNT="$(awk -F: '/^Pages:/ {gsub(/[[:space:]]/, "", $2); print $2}' <<<"$PDF_INFO")"
[[ "$PDF_PAGE_COUNT" =~ ^[1-9][0-9]*$ ]] || { echo "Generated PDF has no pages."; exit 1; }
pdftotext "$PDF_FILE" - | grep -q "CI Reference and PDF Test" || { echo "Generated PDF is missing the letter subject text."; exit 1; }
PDF_TEXT="$(pdftotext -layout "$PDF_FILE" -)"
grep -Fq "Prepared by:" <<<"$PDF_TEXT" || { echo "Issued PDF lacks prepared-by attribution."; exit 1; }
grep -Fq "Approved by:" <<<"$PDF_TEXT" || { echo "Issued PDF lacks approved-by attribution."; exit 1; }
if grep -Fq "Printed by:" <<<"$PDF_TEXT"; then echo "Issued original incorrectly includes print attribution."; exit 1; fi
PRINT_COPY="$(mktemp)"
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Print/$LETTER_ID" -o "$PRINT_COPY"
PRINT_TEXT="$(pdftotext -layout "$PRINT_COPY" -)"
rm -f "$PRINT_COPY"
grep -Fq "Printed by:" <<<"$PRINT_TEXT" || { echo "Explicit print copy lacks print attribution."; exit 1; }
for field in "JAYALAKSHMI SILKS PRIVATE LIMITED" "CI Test Showroom" "CI Test Address" "CI Test Locality" "Kerala, 682028" "0000000000" "ci@example.com" "www.example.com"; do
  grep -Fq "$field" <<<"$PDF_TEXT" || { echo "Grouped address missing from PDF: $field"; exit 1; }
done
PDF_IMAGE_LIST="$(pdfimages -list "$PDF_FILE")"
awk 'NR > 2 && $3 == "image" { found=1 } END { exit !found }' <<<"$PDF_IMAGE_LIST" || { echo "Uploaded correspondence image was not embedded in the generated PDF: $PDF_IMAGE_LIST"; exit 1; }
echo "Generated PDF page size, page count and searchable text verified."
SNAPSHOT_ASSET="$(docker compose exec -T postgres psql -U postgres -d lettervault -tAc "SELECT (\"LetterheadSnapshotJson\"::jsonb ->> 'TemplateArtworkPath') FROM \"Letters\" WHERE \"Id\" = $LETTER_ID" | tr -d '[:space:]')"
[[ "$SNAPSHOT_ASSET" == letterhead-master-*.png ]] || { echo "Approved letter did not capture the master artwork version."; exit 1; }
docker compose exec -T lettervault sh -c 'test -f "$LETTERVAULT_BRANDING_PATH/$1"' sh "$SNAPSHOT_ASSET" || { echo "The captured master artwork asset was not retained."; exit 1; }
PDF_SHA_BEFORE="$(sha256sum "$PDF_FILE" | cut -d' ' -f1)"

# Replace the active master after issue. Historical print/download must remain pinned.
python3 - "$LETTERHEAD_PNG2" <<'PY'
import struct, sys, zlib
width, height = 2480, 3508
def chunk(kind, data):
    return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xffffffff)
rows = []
for y in range(height):
    pixel = bytes((24, 72, 160)) if y < 420 else (bytes((198, 155, 82)) if y == 3250 else bytes((255, 255, 255)))
    rows.append(b"\x00" + pixel * width)
raw = b"".join(rows)
png = b"\x89PNG\r\n\x1a\n"
png += chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
png += chunk(b"IDAT", zlib.compress(raw, 9))
png += chunk(b"IEND", b"")
open(sys.argv[1], "wb").write(png)
PY
curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --form-string "__RequestVerificationToken=$LETTERHEAD_TOKEN" \
  --form "artwork=@$LETTERHEAD_PNG2;type=image/png" \
  "$BASE/Admin/UploadLetterheadArtwork" -o /dev/null
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Pdf/$LETTER_ID" -o "$PDF_AFTER_FILE"
PDF_SHA_AFTER="$(sha256sum "$PDF_AFTER_FILE" | cut -d' ' -f1)"
[[ "$PDF_SHA_BEFORE" == "$PDF_SHA_AFTER" ]] || { echo "Replacing the active master changed an already issued PDF."; exit 1; }
ISSUED_PDF_PATH="$(docker compose exec -T postgres psql -U postgres -d lettervault -tAc "SELECT \"PdfFilePath\" FROM \"Letters\" WHERE \"Id\" = $LETTER_ID" | tr -d '[:space:]')"
docker compose exec -T lettervault rm -f "$ISSUED_PDF_PATH"
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Pdf/$LETTER_ID" -o "$PDF_AFTER_FILE"
[[ "$(head -c 4 "$PDF_AFTER_FILE")" == "%PDF" ]] || { echo "PDF regeneration from the captured historical master failed."; exit 1; }
PDF_SHA_REGENERATED="$(sha256sum "$PDF_AFTER_FILE" | cut -d' ' -f1)"
echo "Issued PDF remains immutable after master replacement; missing-PDF regeneration uses the retained snapshot asset."

SECOND_BODY="$(for n in $(seq -w 1 33); do printf '<p>Compact line %s</p>' "$n"; done)"
SECOND_EXPECTED_REFERENCE="JSPL/CITEST/CIOD/2026-27/000001"
SECOND_DETAILS_URL="$(curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --write-out '%{url_effective}' \
  --data-urlencode "__RequestVerificationToken=$LETTER_CREATE_TOKEN" \
  --data-urlencode "LetterDate=2026-12-13" \
  --data-urlencode "Showroom=CI Test Showroom" \
  --data-urlencode "Department=CI Other Department" \
  --data-urlencode "Subject=CI Scope Isolation Test" \
  --data-urlencode "ContentHtml=$SECOND_BODY" \
  "$BASE/Letters/Create" -o "$LETTER_DETAILS_HTML")"
SECOND_LETTER_ID="${SECOND_DETAILS_URL##*/}"
grep -q "Reference number not yet assigned" "$LETTER_DETAILS_HTML" || { echo "Second draft was numbered before approval."; exit 1; }
submit_letter "$SECOND_LETTER_ID"
approve_letter "$SECOND_LETTER_ID"
grep -q "$SECOND_EXPECTED_REFERENCE" "$LETTER_DETAILS_HTML" || { echo "Second department reference $SECOND_EXPECTED_REFERENCE missing after approval."; exit 1; }

COMPACT_PDF="$(mktemp)"
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Pdf/$SECOND_LETTER_ID" -o "$COMPACT_PDF"
[[ "$(pdfinfo "$COMPACT_PDF" | awk '/^Pages:/ {print $2}')" == "1" ]] || { echo "33 short paragraphs should fit a single A4 page."; exit 1; }
COMPACT_TEXT="$(pdftotext "$COMPACT_PDF" -)"
grep -Fq "Compact line 33" <<<"$COMPACT_TEXT" || { echo "Compact sample lost body text."; exit 1; }
python3 - "$COMPACT_PDF" "$SECOND_EXPECTED_REFERENCE" <<'PY'
import subprocess, sys, xml.etree.ElementTree as ET
root = ET.fromstring(subprocess.check_output(['pdftotext', '-bbox-layout', sys.argv[1], '-']))
words = list(root.findall('.//{*}word'))
ref = next(w for w in words if w.text == sys.argv[2])
body = next(w for w in words if w.text == 'Compact')
# Poppler may split one visual line into multiple logical XML line elements.
tokens = [w.text or '' for w in words]
# Satoshi's ti ligature can be split in Poppler's text map; test the unambiguous boundaries of the subject.
subject_index = next((i for i in range(len(tokens)-3) if tokens[i:i+2] == ['CI', 'Scope'] and 'Test' in tokens[i+2:i+6]), None)
assert subject_index is not None, f"Subject text missing or split unexpectedly: {tokens[:80]}"
subject = words[subject_index]
expected_left = 20 * 72 / 25.4
for node in (ref, body, subject):
    assert abs(float(node.attrib['xMin']) - expected_left) < 3, f"Left-margin mismatch: {node.attrib}"
# The bottom line of the fixed header ends near 46 mm; the reference must be below it.
assert float(ref.attrib['yMin']) > 46 * 72 / 25.4
page_index = next((i for i in range(len(tokens)-3) if tokens[i:i+4] == ['Page', '1', 'of', '1']), None)
assert page_index is not None, f'Page number missing: {tokens[-40:]}'
page_number = words[page_index]
assert 270 * 72 / 25.4 < float(page_number.attrib['yMin']) < 277 * 72 / 25.4, page_number.attrib
PY
rm -f "$COMPACT_PDF"
echo 'Verified 33 paragraphs and aligned PDF coordinates in one A4 page.'

THIRD_BODY="$(for n in $(seq -w 1 100); do printf '<p>Repeated line %s</p>' "$n"; done)"
THIRD_EXPECTED_REFERENCE="JSPL/CITEST/ADM/2026-27/000002"
THIRD_DETAILS_URL="$(curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --write-out '%{url_effective}' \
  --data-urlencode "__RequestVerificationToken=$LETTER_CREATE_TOKEN" \
  --data-urlencode "LetterDate=2026-12-13" \
  --data-urlencode "Showroom=CI Test Showroom" \
  --data-urlencode "Department=Administration" \
  --data-urlencode "Subject=CI Reference Increment Test" \
  --data-urlencode "ContentHtml=$THIRD_BODY" \
  "$BASE/Letters/Create" -o "$LETTER_DETAILS_HTML")"
THIRD_LETTER_ID="${THIRD_DETAILS_URL##*/}"
submit_letter "$THIRD_LETTER_ID"
approve_letter "$THIRD_LETTER_ID"
grep -q "$THIRD_EXPECTED_REFERENCE" "$LETTER_DETAILS_HTML" || { echo "Sequential reference $THIRD_EXPECTED_REFERENCE missing after approval."; exit 1; }

LONG_PDF="$(mktemp)"
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Pdf/$THIRD_LETTER_ID" -o "$LONG_PDF"
LONG_PAGES="$(pdfinfo "$LONG_PDF" | awk '/^Pages:/ {print $2}')"
[[ "$LONG_PAGES" -gt 1 ]] || { echo "100 paragraphs must exercise pagination."; exit 1; }
FIRST_TEXT="$(pdftotext -f 1 -l 1 "$LONG_PDF" -)"
LAST_TEXT="$(pdftotext -f "$LONG_PAGES" -l "$LONG_PAGES" "$LONG_PDF" -)"
CONTINUATION_TEXT="$(pdftotext -f 2 -l "$LONG_PAGES" "$LONG_PDF" -)"
grep -Fq "$THIRD_EXPECTED_REFERENCE" <<<"$FIRST_TEXT" || { echo "Reference missing from first page"; printf "%s\n" "$FIRST_TEXT"; exit 1; }
grep -Fq "CI Reference Increment Test" <<<"$FIRST_TEXT" || { echo "Subject missing from first page"; printf "%s\n" "$FIRST_TEXT"; exit 1; }
if grep -Fq "$THIRD_EXPECTED_REFERENCE" <<<"$CONTINUATION_TEXT" || grep -Fq "CI Reference Increment Test" <<<"$CONTINUATION_TEXT" || grep -Fq "13 December 2026" <<<"$CONTINUATION_TEXT"; then echo "First-page metadata repeated."; exit 1; fi
if grep -Fq "Prepared by:" <<<"$FIRST_TEXT" || grep -Fq "Approved by:" <<<"$FIRST_TEXT"; then echo "Final-page attribution repeated on page one."; exit 1; fi
grep -Fq "Prepared by:" <<<"$LAST_TEXT" || { echo "Preparer missing from last page"; printf "%s\n" "$LAST_TEXT"; exit 1; }
grep -Fq "Approved by:" <<<"$LAST_TEXT" || { echo "Approver missing from last page"; printf "%s\n" "$LAST_TEXT"; exit 1; }
grep -Fq "Repeated line 100" <<<"$LAST_TEXT" || { echo "Final body line missing"; printf "%s\n" "$LAST_TEXT"; exit 1; }
for ((page=1; page<=LONG_PAGES; page++)); do
  PAGE_TEXT="$(pdftotext -f "$page" -l "$page" "$LONG_PDF" -)"
  grep -Fq "JAYALAKSHMI SILKS PRIVATE LIMITED" <<<"$PAGE_TEXT" || { echo "Header missing on page $page"; exit 1; }
  grep -Fq "Page $page of $LONG_PAGES" <<<"$PAGE_TEXT" || { echo "Page numbering missing on page $page"; printf "%s\n" "$PAGE_TEXT"; exit 1; }
done
rm -f "$LONG_PDF"
echo "Verified $LONG_PAGES PDF pages: repeating header, first-only metadata, final-only attribution, footer numbers and final body line."

CONCURRENT_PIDS=()
for n in 1 2 3; do
  curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" \
    --write-out '%{url_effective}' \
    --data-urlencode "__RequestVerificationToken=$LETTER_CREATE_TOKEN" \
    --data-urlencode "LetterDate=2026-12-13" \
    --data-urlencode "Showroom=CI Test Showroom" \
    --data-urlencode "Department=Administration" \
    --data-urlencode "Subject=CI Concurrent Approval $n" \
    --data-urlencode "ContentHtml=<p>Concurrent counter test $n</p>" \
    "$BASE/Letters/Create" -o "$CONCURRENT_DIR/details-$n.html" > "$CONCURRENT_DIR/url-$n" &
  CONCURRENT_PIDS+=("$!")
done
for pid in "${CONCURRENT_PIDS[@]}"; do wait "$pid" || { echo "Concurrent draft creation failed."; exit 1; }; done

for n in 1 2 3; do
  CONCURRENT_URL="$(cat "$CONCURRENT_DIR/url-$n")"
  CONCURRENT_ID="${CONCURRENT_URL##*/}"
  grep -q "Reference number not yet assigned" "$CONCURRENT_DIR/details-$n.html" || { echo "Concurrent draft $n was numbered before approval."; exit 1; }
  curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Details/$CONCURRENT_ID" -o "$CONCURRENT_DIR/details-$n.html"
  SUBMIT_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$CONCURRENT_DIR/details-$n.html" | head -n1)"
  [[ -n "$SUBMIT_TOKEN" ]] || { echo "Concurrent submit token missing for letter $CONCURRENT_ID."; exit 1; }
  curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
    --data-urlencode "__RequestVerificationToken=$SUBMIT_TOKEN" --data-urlencode "id=$CONCURRENT_ID" \
    "$BASE/Letters/SubmitForApproval" -o "$CONCURRENT_DIR/submitted-$n.html"
  APPROVE_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$CONCURRENT_DIR/submitted-$n.html" | head -n1)"
  [[ -n "$APPROVE_TOKEN" ]] || { echo "Concurrent approval token missing for letter $CONCURRENT_ID."; exit 1; }
  printf '%s\n%s\n' "$CONCURRENT_ID" "$APPROVE_TOKEN" > "$CONCURRENT_DIR/approval-$n"
done

CONCURRENT_APPROVAL_PIDS=()
for n in 1 2 3; do
  CONCURRENT_ID="$(sed -n '1p' "$CONCURRENT_DIR/approval-$n")"
  APPROVE_TOKEN="$(sed -n '2p' "$CONCURRENT_DIR/approval-$n")"
  curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" \
    --data-urlencode "__RequestVerificationToken=$APPROVE_TOKEN" --data-urlencode "id=$CONCURRENT_ID" \
    "$BASE/Letters/Approve" -o "$CONCURRENT_DIR/approved-$n.html" &
  CONCURRENT_APPROVAL_PIDS+=("$!")
done
for pid in "${CONCURRENT_APPROVAL_PIDS[@]}"; do wait "$pid" || { echo "Concurrent approval failed."; exit 1; }; done
for n in 1 2 3; do
  CONCURRENT_ID="$(sed -n '1p' "$CONCURRENT_DIR/approval-$n")"
  curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Details/$CONCURRENT_ID" -o "$CONCURRENT_DIR/verified-$n.html"
done
for n in 3 4 5; do
  CONCURRENT_REFERENCE="JSPL/CITEST/ADM/2026-27/00000$n"
  grep -R -q "$CONCURRENT_REFERENCE" "$CONCURRENT_DIR"/verified-*.html || { echo "Concurrent approval reference $CONCURRENT_REFERENCE was not allocated exactly once."; exit 1; }
done

curl --silent --show-error --fail --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" "$BASE/Admin/Users" -o "$USERS_HTML"
USERS_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$USERS_HTML" | head -n1)"
[[ -n "$USERS_TOKEN" ]] || { echo "User administration anti-forgery token missing."; exit 1; }
curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$USERS_TOKEN" \
  --data-urlencode "username=cireader" \
  --data-urlencode "displayName=CI Reader" \
  --data-urlencode "password=CiReaderPassword123!Aa" \
  --data-urlencode "role=CI Scoped Viewer" \
  --data-urlencode "departmentIds=1" \
  --data-urlencode "showroomIds=1" \
  "$BASE/Admin/CreateUser" -o /dev/null
curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$USERS_TOKEN" \
  --data-urlencode "username=ciarchiver" \
  --data-urlencode "displayName=CI Archiver" \
  --data-urlencode "password=CiArchiverPassword123!Aa" \
  --data-urlencode "role=CI Scoped Creator Archivist" \
  --data-urlencode "departmentIds=1" \
  --data-urlencode "showroomIds=1" \
  "$BASE/Admin/CreateUser" -o /dev/null

curl --silent --show-error --fail --cookie-jar "$READER_COOKIE_JAR" "$BASE/Account/Login" -o "$READER_LOGIN_HTML"
READER_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$READER_LOGIN_HTML" | head -n1)"
[[ -n "$READER_TOKEN" ]] || { echo "Scoped user login token missing."; exit 1; }
READER_LOGIN_URL="$(curl --silent --show-error --fail --location --cookie "$READER_COOKIE_JAR" --cookie-jar "$READER_COOKIE_JAR" \
  --write-out '%{url_effective}' \
  --data-urlencode "__RequestVerificationToken=$READER_TOKEN" \
  --data-urlencode "username=cireader" \
  --data-urlencode "password=CiReaderPassword123!Aa" \
  "$BASE/Account/Login" -o /dev/null)"
[[ "$READER_LOGIN_URL" == "$BASE/Letters" ]] || { echo "Scoped user was not routed to its permitted module: $READER_LOGIN_URL"; exit 1; }

READER_LETTERS_STATUS="$(curl --silent --output "$LETTERS_HTML" --write-out '%{http_code}' --cookie "$READER_COOKIE_JAR" "$BASE/Letters")"
[[ "$READER_LETTERS_STATUS" == "200" ]] || { echo "Scoped viewer cannot view correspondence (HTTP $READER_LETTERS_STATUS)."; exit 1; }
grep -q "$EXPECTED_REFERENCE" "$LETTERS_HTML" || { echo "Scoped viewer cannot see the letter in its assigned department and showroom."; exit 1; }
grep -q "$THIRD_EXPECTED_REFERENCE" "$LETTERS_HTML" || { echo "Scoped viewer cannot see the second letter in its assigned department/showroom scope."; exit 1; }
grep -q "$SECOND_EXPECTED_REFERENCE" "$LETTERS_HTML" && { echo "Scoped viewer can see a letter outside its assigned department/showroom intersection."; exit 1; }
grep -q "New letter" "$LETTERS_HTML" && { echo "Read-only custom role incorrectly sees Create action."; exit 1; }
READER_PDF_STATUS="$(curl --silent --output "$PDF_FILE" --write-out '%{http_code}' --cookie "$READER_COOKIE_JAR" "$BASE/Letters/Pdf/$LETTER_ID")"
[[ "$READER_PDF_STATUS" == "200" && "$(head -c 4 "$PDF_FILE")" == "%PDF" ]] || { echo "Scoped viewer cannot download its permitted PDF (HTTP $READER_PDF_STATUS)."; exit 1; }
SECOND_DETAILS_STATUS="$(curl --silent --output /dev/null --write-out '%{http_code}' --cookie "$READER_COOKIE_JAR" "$BASE/Letters/Details/$SECOND_LETTER_ID")"
[[ "$SECOND_DETAILS_STATUS" == "404" ]] || { echo "Out-of-scope letter detail should return 404, got $SECOND_DETAILS_STATUS."; exit 1; }
SECOND_PDF_STATUS="$(curl --silent --output /dev/null --write-out '%{http_code}' --cookie "$READER_COOKIE_JAR" "$BASE/Letters/Pdf/$SECOND_LETTER_ID")"
[[ "$SECOND_PDF_STATUS" == "404" ]] || { echo "Out-of-scope PDF should return 404, got $SECOND_PDF_STATUS."; exit 1; }
for restricted_path in "/Letters/Create" "/Admin/Users" "/Admin/Organization" "/Admin/Letterhead" "/Dashboard"; do
  RESTRICTED_RESULT="$(curl --silent --output /dev/null --write-out '%{http_code} %{redirect_url}' --cookie "$READER_COOKIE_JAR" "$BASE$restricted_path")"
  RESTRICTED_STATUS="${RESTRICTED_RESULT%% *}"
  RESTRICTED_REDIRECT="${RESTRICTED_RESULT#* }"
  [[ "$RESTRICTED_STATUS" == "302" && "$RESTRICTED_REDIRECT" == *"/Account/Denied"* ]] || { echo "Expected access-denied redirect for $restricted_path, got $RESTRICTED_RESULT."; exit 1; }
done

curl --silent --show-error --fail --cookie-jar "$ARCHIVER_COOKIE_JAR" "$BASE/Account/Login" -o "$ARCHIVER_LOGIN_HTML"
ARCHIVER_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$ARCHIVER_LOGIN_HTML" | head -n1)"
[[ -n "$ARCHIVER_TOKEN" ]] || { echo "Archivist login token missing."; exit 1; }
curl --silent --show-error --fail --location --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$ARCHIVER_TOKEN" \
  --data-urlencode "username=ciarchiver" \
  --data-urlencode "password=CiArchiverPassword123!Aa" \
  "$BASE/Account/Login" -o /dev/null

curl --silent --show-error --fail --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" "$BASE/Admin/Users" -o "$DETAILS_HTML"
ARCHIVER_USERS_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$DETAILS_HTML" | head -n1)"
[[ -n "$ARCHIVER_USERS_TOKEN" ]] || { echo "User manager form token missing."; exit 1; }
ESCALATION_RESULT="$(curl --silent --show-error --fail --location --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$ARCHIVER_USERS_TOKEN" \
  --data-urlencode "username=ci-escalated" \
  --data-urlencode "displayName=CI Escalated" \
  --data-urlencode "password=CiEscalatedPassword123!Aa" \
  --data-urlencode "role=Administrator" \
  --data-urlencode "departmentIds=1" \
  --data-urlencode "showroomIds=1" \
  "$BASE/Admin/CreateUser")"
grep -q "You cannot assign permissions your account does not hold" <<< "$ESCALATION_RESULT" || { echo "User manager was able to assign an elevated Administrator role."; exit 1; }
! grep -q "ci-escalated" <<< "$ESCALATION_RESULT" || { echo "Privilege escalation account was unexpectedly created."; exit 1; }
BASIC_CREATE_RESULT="$(curl --silent --show-error --fail --location --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$ARCHIVER_USERS_TOKEN" \
  --data-urlencode "username=ci-basic" \
  --data-urlencode "displayName=CI Basic" \
  --data-urlencode "password=CiBasicPassword123!Aa" \
  --data-urlencode "role=User" \
  --data-urlencode "departmentIds=1" \
  --data-urlencode "showroomIds=1" \
  "$BASE/Admin/CreateUser")"
grep -q "ci-basic" <<< "$BASIC_CREATE_RESULT" || { echo "Delegated user manager could not assign the standard User profile."; exit 1; }

curl --silent --show-error --fail --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" "$BASE/Letters/Create" -o "$DETAILS_HTML"
ARCHIVER_CREATE_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$DETAILS_HTML" | head -n1)"
[[ -n "$ARCHIVER_CREATE_TOKEN" ]] || { echo "Scoped creator form token missing."; exit 1; }
OUT_OF_SCOPE_CREATE_STATUS="$(curl --silent --output "$DETAILS_HTML" --write-out '%{http_code}' --cookie "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$ARCHIVER_CREATE_TOKEN" \
  --data-urlencode "LetterDate=2026-12-13" \
  --data-urlencode "Showroom=CI Test Showroom" \
  --data-urlencode "Department=CI Other Department" \
  --data-urlencode "Subject=Out of scope creation attempt" \
  --data-urlencode "ContentHtml=<p>Must not be saved</p>" \
  "$BASE/Letters/Create")"
[[ "$OUT_OF_SCOPE_CREATE_STATUS" == "200" ]] || { echo "Out-of-scope create should return validation view, got $OUT_OF_SCOPE_CREATE_STATUS."; exit 1; }
grep -q "Select a department assigned to your account" "$DETAILS_HTML" || { echo "Out-of-scope create was not rejected by server-side scope validation."; exit 1; }

curl --silent --show-error --fail --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" "$BASE/Letters/Create" -o "$DETAILS_HTML"
ARCHIVER_CREATE_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$DETAILS_HTML" | head -n1)"
[[ -n "$ARCHIVER_CREATE_TOKEN" ]] || { echo "Scoped creator form token missing."; exit 1; }
ARCHIVER_DRAFT_URL="$(curl --silent --show-error --fail --location --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" \
  --write-out '%{url_effective}' \
  --data-urlencode "__RequestVerificationToken=$ARCHIVER_CREATE_TOKEN" \
  --data-urlencode "LetterDate=2026-12-13" \
  --data-urlencode "Showroom=CI Test Showroom" \
  --data-urlencode "Department=Administration" \
  --data-urlencode "Subject=CI Scoped Creator Draft" \
  --data-urlencode "ContentHtml=<p>Owned draft for scope validation</p>" \
  "$BASE/Letters/Create" -o "$DETAILS_HTML")"
ARCHIVER_DRAFT_ID="${ARCHIVER_DRAFT_URL##*/}"
curl --silent --show-error --fail --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" "$BASE/Letters/Edit/$ARCHIVER_DRAFT_ID" -o "$DETAILS_HTML"
EDIT_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$DETAILS_HTML" | head -n1)"
[[ -n "$EDIT_TOKEN" ]] || { echo "Owned draft edit form token missing."; exit 1; }
OUT_OF_SCOPE_EDIT_STATUS="$(curl --silent --output "$DETAILS_HTML" --write-out '%{http_code}' --cookie "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$EDIT_TOKEN" \
  --data-urlencode "Id=$ARCHIVER_DRAFT_ID" \
  --data-urlencode "LetterDate=2026-12-13" \
  --data-urlencode "Showroom=CI Test Showroom" \
  --data-urlencode "Department=CI Other Department" \
  --data-urlencode "Subject=Tampered out of scope edit" \
  --data-urlencode "ContentHtml=<p>Must not be saved</p>" \
  "$BASE/Letters/Edit/$ARCHIVER_DRAFT_ID")"
[[ "$OUT_OF_SCOPE_EDIT_STATUS" == "200" ]] || { echo "Out-of-scope edit should return validation view, got $OUT_OF_SCOPE_EDIT_STATUS."; exit 1; }
grep -q "Select a department assigned to your account" "$DETAILS_HTML" || { echo "Out-of-scope edit was not rejected by server-side scope validation."; exit 1; }

curl --silent --show-error --fail --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" "$BASE/Letters/Details/$LETTER_ID" -o "$DETAILS_HTML"
DETAILS_TOKEN=
DETAILS_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$DETAILS_HTML" | head -n1)"
[[ -n "$DETAILS_TOKEN" ]] || { echo "Archivist details anti-forgery token missing."; exit 1; }
OUT_OF_SCOPE_ARCHIVE="$(curl --silent --output /dev/null --write-out '%{http_code}' --cookie "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$DETAILS_TOKEN" --data-urlencode "id=$SECOND_LETTER_ID" "$BASE/Letters/Archive")"
[[ "$OUT_OF_SCOPE_ARCHIVE" == "404" ]] || { echo "Out-of-scope Archive should return 404, got $OUT_OF_SCOPE_ARCHIVE."; exit 1; }
OUT_OF_SCOPE_RESTORE="$(curl --silent --output /dev/null --write-out '%{http_code}' --cookie "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$DETAILS_TOKEN" --data-urlencode "id=$SECOND_LETTER_ID" "$BASE/Letters/Restore")"
[[ "$OUT_OF_SCOPE_RESTORE" == "404" ]] || { echo "Out-of-scope Restore should return 404, got $OUT_OF_SCOPE_RESTORE."; exit 1; }
IN_SCOPE_ARCHIVE="$(curl --silent --output /dev/null --write-out '%{http_code}' --cookie "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$DETAILS_TOKEN" --data-urlencode "id=$LETTER_ID" "$BASE/Letters/Archive")"
[[ "$IN_SCOPE_ARCHIVE" == "302" ]] || { echo "In-scope Archive should succeed, got $IN_SCOPE_ARCHIVE."; exit 1; }
IN_SCOPE_RESTORE="$(curl --silent --output /dev/null --write-out '%{http_code}' --cookie "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$DETAILS_TOKEN" --data-urlencode "id=$LETTER_ID" "$BASE/Letters/Restore")"
[[ "$IN_SCOPE_RESTORE" == "302" ]] || { echo "In-scope Restore should succeed, got $IN_SCOPE_RESTORE."; exit 1; }

curl --silent --show-error --fail --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" "$BASE/Admin/Users" -o "$USERS_HTML"
SUPERADMIN_USERS_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$USERS_HTML" | head -n1)"
[[ -n "$SUPERADMIN_USERS_TOKEN" ]] || { echo "Superadmin user-management token missing."; exit 1; }
CIARCHIVER_ID="$(python3 - "$USERS_HTML" ciarchiver <<'PY'
import re, sys
html = open(sys.argv[1], encoding="utf-8").read()
match = re.search(r'data-username="' + re.escape(sys.argv[2]) + r'" data-user-id="(\d+)"', html)
print(match.group(1) if match else "")
PY
)"
CIADMIN_ID="$(python3 - "$USERS_HTML" ciadmin <<'PY'
import re, sys
html = open(sys.argv[1], encoding="utf-8").read()
match = re.search(r'data-username="' + re.escape(sys.argv[2]) + r'" data-user-id="(\d+)"', html)
print(match.group(1) if match else "")
PY
)"
[[ -n "$CIARCHIVER_ID" && -n "$CIADMIN_ID" ]] || { echo "Could not resolve Superadmin toggle target IDs."; exit 1; }
# Use the existing scoped creator/archivist account as a manager so the
# end-to-end workflow tests do not exceed the per-IP login attempt limit.
CI_BASIC_ID="$(python3 - "$USERS_HTML" ci-basic <<'PY'
import re, sys
html = open(sys.argv[1], encoding="utf-8").read()
match = re.search(r'data-username="' + re.escape(sys.argv[2]) + r'" data-user-id="(\d+)"', html)
print(match.group(1) if match else "")
PY
)"
[[ -n "$CI_BASIC_ID" ]] || { echo "Could not resolve basic user account ID."; exit 1; }
curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SUPERADMIN_USERS_TOKEN" \
  --data-urlencode "id=$CIARCHIVER_ID" --data-urlencode "displayName=CI Archiver" \
  --data-urlencode "role=CI Scoped Creator Archivist" --data-urlencode "departmentIds=2" \
  --data-urlencode "showroomIds=1" --data-urlencode "reportingManagerId=" \
  "$BASE/Admin/UpdateUserAssignment" -o /dev/null
curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SUPERADMIN_USERS_TOKEN" \
  --data-urlencode "id=$CI_BASIC_ID" --data-urlencode "displayName=CI Basic" \
  --data-urlencode "role=User" --data-urlencode "departmentIds=1" \
  --data-urlencode "showroomIds=1" --data-urlencode "reportingManagerId=$CIARCHIVER_ID" \
  "$BASE/Admin/UpdateUserAssignment" -o /dev/null

# A non-Superadmin creator with no Reporting Manager must be able to self-approve.
curl --silent --show-error --fail --cookie "$ARCHIVER_COOKIE_JAR" "$BASE/Letters/Details/$ARCHIVER_DRAFT_ID" -o "$DETAILS_HTML"
SELF_SUBMIT_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$DETAILS_HTML" | head -n1)"
curl --silent --show-error --fail --location --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SELF_SUBMIT_TOKEN" --data-urlencode "id=$ARCHIVER_DRAFT_ID" \
  "$BASE/Letters/SubmitForApproval" -o "$DETAILS_HTML"
grep -q "No Reporting Manager is assigned. You can approve this draft yourself." "$DETAILS_HTML" || { echo "Unassigned creator was not offered self-approval."; exit 1; }
SELF_APPROVE_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$DETAILS_HTML" | head -n1)"
curl --silent --show-error --fail --location --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SELF_APPROVE_TOKEN" --data-urlencode "id=$ARCHIVER_DRAFT_ID" \
  "$BASE/Letters/Approve" -o "$DETAILS_HTML"
SELF_USER_EXPECTED_REFERENCE="JSPL/CITEST/ADM/2026-27/000006"
grep -q "$SELF_USER_EXPECTED_REFERENCE" "$DETAILS_HTML" || { echo "Unassigned standard user could not self-approve and receive a reference."; exit 1; }

: > "$READER_COOKIE_JAR"
curl --silent --show-error --fail --cookie-jar "$READER_COOKIE_JAR" "$BASE/Account/Login" -o "$READER_LOGIN_HTML"
SUBORDINATE_LOGIN_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$READER_LOGIN_HTML" | head -n1)"
curl --silent --show-error --fail --location --cookie "$READER_COOKIE_JAR" --cookie-jar "$READER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SUBORDINATE_LOGIN_TOKEN" \
  --data-urlencode "username=ci-basic" --data-urlencode "password=CiBasicPassword123!Aa" \
  "$BASE/Account/Login" -o /dev/null

curl --silent --show-error --fail --cookie "$READER_COOKIE_JAR" "$BASE/Letters/Create" -o "$LETTER_CREATE_HTML"
SUBORDINATE_CREATE_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$LETTER_CREATE_HTML" | head -n1)"
MANAGER_LETTER_URL="$(curl --silent --show-error --fail --location --cookie "$READER_COOKIE_JAR" --cookie-jar "$READER_COOKIE_JAR" \
  --write-out '%{url_effective}' \
  --data-urlencode "__RequestVerificationToken=$SUBORDINATE_CREATE_TOKEN" \
  --data-urlencode "LetterDate=2026-12-13" --data-urlencode "Showroom=CI Test Showroom" \
  --data-urlencode "Department=Administration" --data-urlencode "Subject=CI Manager Approval Test" \
  --data-urlencode "ContentHtml=<p>Approval must be by the assigned manager</p>" \
  "$BASE/Letters/Create" -o "$LETTER_DETAILS_HTML")"
MANAGER_LETTER_ID="${MANAGER_LETTER_URL##*/}"
curl --silent --show-error --fail --cookie "$READER_COOKIE_JAR" "$BASE/Letters/Details/$MANAGER_LETTER_ID" -o "$LETTER_DETAILS_HTML"
SUBMIT_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$LETTER_DETAILS_HTML" | head -n1)"
curl --silent --show-error --fail --location --cookie "$READER_COOKIE_JAR" --cookie-jar "$READER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SUBMIT_TOKEN" --data-urlencode "id=$MANAGER_LETTER_ID" \
  "$BASE/Letters/SubmitForApproval" -o "$LETTER_DETAILS_HTML"
grep -q "CI Archiver" "$LETTER_DETAILS_HTML" || { echo "Submitted letter was not routed to its Reporting Manager."; exit 1; }
SELF_APPROVE_STATUS="$(curl --silent --output /dev/null --dump-header "$AUTH_HEADERS" --write-out '%{http_code}' --cookie "$READER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SUBMIT_TOKEN" --data-urlencode "id=$MANAGER_LETTER_ID" "$BASE/Letters/Approve")"
[[ "$SELF_APPROVE_STATUS" == "302" ]] && grep -qi "/Account/Denied" "$AUTH_HEADERS" || { echo "Creator bypassed assigned Reporting Manager approval (HTTP $SELF_APPROVE_STATUS)."; exit 1; }

APPROVALS_STATUS="$(curl --silent --output "$DETAILS_HTML" --write-out '%{http_code}' --cookie "$ARCHIVER_COOKIE_JAR" "$BASE/Letters/Approvals")"
[[ "$APPROVALS_STATUS" == "200" ]] || { echo "Assigned manager cannot open approval inbox (HTTP $APPROVALS_STATUS)."; exit 1; }
grep -q "CI Manager Approval Test" "$DETAILS_HTML" || { echo "Assigned approval is missing from the manager inbox."; exit 1; }
curl --silent --show-error --fail --cookie "$ARCHIVER_COOKIE_JAR" "$BASE/Letters/Details/$MANAGER_LETTER_ID" -o "$DETAILS_HTML"
MANAGER_APPROVE_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$DETAILS_HTML" | head -n1)"
curl --silent --show-error --fail --location --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$MANAGER_APPROVE_TOKEN" --data-urlencode "id=$MANAGER_LETTER_ID" \
  "$BASE/Letters/Approve" -o "$DETAILS_HTML"
MANAGER_EXPECTED_REFERENCE="JSPL/CITEST/ADM/2026-27/000007"
grep -q "$MANAGER_EXPECTED_REFERENCE" "$DETAILS_HTML" || { echo "Assigned manager did not approve and number the letter."; exit 1; }
MANAGER_PDF_STATUS="$(curl --silent --output "$PDF_FILE" --write-out '%{http_code}' --cookie "$ARCHIVER_COOKIE_JAR" "$BASE/Letters/Pdf/$MANAGER_LETTER_ID")"
[[ "$MANAGER_PDF_STATUS" == "200" && "$(head -c 4 "$PDF_FILE")" == "%PDF" ]] || { echo "Approver could not retrieve the issued PDF outside their normal scope."; exit 1; }

# Rejection must retain no reference; creator can correct and resubmit.
curl --silent --show-error --fail --cookie "$READER_COOKIE_JAR" "$BASE/Letters/Create" -o "$LETTER_CREATE_HTML"
SUBORDINATE_CREATE_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$LETTER_CREATE_HTML" | head -n1)"
REJECT_LETTER_URL="$(curl --silent --show-error --fail --location --cookie "$READER_COOKIE_JAR" --cookie-jar "$READER_COOKIE_JAR" \
  --write-out '%{url_effective}' \
  --data-urlencode "__RequestVerificationToken=$SUBORDINATE_CREATE_TOKEN" \
  --data-urlencode "LetterDate=2026-12-13" --data-urlencode "Showroom=CI Test Showroom" \
  --data-urlencode "Department=Administration" --data-urlencode "Subject=CI Rejection and Resubmission Test" \
  --data-urlencode "ContentHtml=<p>Initial rejected draft</p>" \
  "$BASE/Letters/Create" -o "$LETTER_DETAILS_HTML")"
REJECT_LETTER_ID="${REJECT_LETTER_URL##*/}"
curl --silent --show-error --fail --cookie "$READER_COOKIE_JAR" "$BASE/Letters/Details/$REJECT_LETTER_ID" -o "$LETTER_DETAILS_HTML"
SUBMIT_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$LETTER_DETAILS_HTML" | head -n1)"
curl --silent --show-error --fail --location --cookie "$READER_COOKIE_JAR" --cookie-jar "$READER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SUBMIT_TOKEN" --data-urlencode "id=$REJECT_LETTER_ID" \
  "$BASE/Letters/SubmitForApproval" -o /dev/null
curl --silent --show-error --fail --cookie "$ARCHIVER_COOKIE_JAR" "$BASE/Letters/Details/$REJECT_LETTER_ID" -o "$DETAILS_HTML"
REJECT_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$DETAILS_HTML" | head -n1)"
REJECT_STATUS="$(curl --silent --show-error --output "$DETAILS_HTML" --write-out '%{http_code}' --cookie "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$REJECT_TOKEN" --data-urlencode "id=$REJECT_LETTER_ID" \
  --data-urlencode "reason=Incorrect recipient details" "$BASE/Letters/Reject")"
[[ "$REJECT_STATUS" == "302" ]] || { echo "Manager rejection failed (HTTP $REJECT_STATUS)."; exit 1; }
curl --silent --show-error --fail --cookie "$READER_COOKIE_JAR" "$BASE/Letters/Details/$REJECT_LETTER_ID" -o "$LETTER_DETAILS_HTML"
grep -q "Incorrect recipient details" "$LETTER_DETAILS_HTML" || { echo "Rejection reason was not returned to creator."; exit 1; }
grep -q "Reference number not yet assigned" "$LETTER_DETAILS_HTML" || { echo "Rejected draft unexpectedly received a reference number."; exit 1; }
curl --silent --show-error --fail --cookie "$READER_COOKIE_JAR" "$BASE/Letters/Edit/$REJECT_LETTER_ID" -o "$LETTER_CREATE_HTML"
EDIT_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$LETTER_CREATE_HTML" | head -n1)"
RESUBMIT_STATUS="$(curl --silent --show-error --output "$LETTER_DETAILS_HTML" --write-out '%{http_code}' --cookie "$READER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$EDIT_TOKEN" --data-urlencode "Id=$REJECT_LETTER_ID" \
  --data-urlencode "LetterDate=2026-12-13" --data-urlencode "Showroom=CI Test Showroom" \
  --data-urlencode "Department=Administration" --data-urlencode "Subject=CI Corrected Resubmitted Letter" \
  --data-urlencode "ContentHtml=<p>Corrected content</p>" "$BASE/Letters/Edit/$REJECT_LETTER_ID")"
[[ "$RESUBMIT_STATUS" == "302" ]] || { echo "Creator could not edit rejected draft (HTTP $RESUBMIT_STATUS)."; exit 1; }
curl --silent --show-error --fail --cookie "$READER_COOKIE_JAR" "$BASE/Letters/Details/$REJECT_LETTER_ID" -o "$LETTER_DETAILS_HTML"
SUBMIT_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$LETTER_DETAILS_HTML" | head -n1)"
curl --silent --show-error --fail --location --cookie "$READER_COOKIE_JAR" --cookie-jar "$READER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SUBMIT_TOKEN" --data-urlencode "id=$REJECT_LETTER_ID" \
  "$BASE/Letters/SubmitForApproval" -o /dev/null
curl --silent --show-error --fail --cookie "$ARCHIVER_COOKIE_JAR" "$BASE/Letters/Details/$REJECT_LETTER_ID" -o "$DETAILS_HTML"
MANAGER_APPROVE_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$DETAILS_HTML" | head -n1)"
curl --silent --show-error --fail --location --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$MANAGER_APPROVE_TOKEN" --data-urlencode "id=$REJECT_LETTER_ID" \
  "$BASE/Letters/Approve" -o "$DETAILS_HTML"
RESUBMITTED_EXPECTED_REFERENCE="JSPL/CITEST/ADM/2026-27/000008"
grep -q "$RESUBMITTED_EXPECTED_REFERENCE" "$DETAILS_HTML" || { echo "Resubmitted letter was not approved and numbered."; exit 1; }

PROMOTE_RESULT="$(curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SUPERADMIN_USERS_TOKEN" --data-urlencode "id=$CIARCHIVER_ID" \
  "$BASE/Admin/ToggleSuperAdmin")"
grep -q "Superadmin access granted to ciarchiver" <<< "$PROMOTE_RESULT" || { echo "Superadmin promotion did not complete."; exit 1; }
STALE_PROMOTED_SESSION="$(curl --silent --output /dev/null --write-out '%{http_code} %{redirect_url}' --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" "$BASE/Admin/Organization")"
[[ "$STALE_PROMOTED_SESSION" == 302*"/Account/Login"* ]] || { echo "Promotion did not invalidate the old user session: $STALE_PROMOTED_SESSION"; exit 1; }

curl --silent --show-error --fail --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" "$BASE/Account/Login" -o "$ARCHIVER_LOGIN_HTML"
ARCHIVER_RELOGIN_TOKEN="$(sed -n 's/.*name="__RequestVerificationToken" type="hidden" value="\([^"]*\)".*/\1/p' "$ARCHIVER_LOGIN_HTML" | head -n1)"
[[ -n "$ARCHIVER_RELOGIN_TOKEN" ]] || { echo "Promoted Superadmin re-login token missing."; exit 1; }
curl --silent --show-error --fail --location --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$ARCHIVER_RELOGIN_TOKEN" \
  --data-urlencode "username=ciarchiver" \
  --data-urlencode "password=CiArchiverPassword123!Aa" \
  "$BASE/Account/Login" -o /dev/null
PROMOTED_ORG_STATUS="$(curl --silent --output /dev/null --write-out '%{http_code}' --cookie "$ARCHIVER_COOKIE_JAR" "$BASE/Admin/Organization")"
[[ "$PROMOTED_ORG_STATUS" == "200" ]] || { echo "Promoted Superadmin did not receive global administration access (HTTP $PROMOTED_ORG_STATUS)."; exit 1; }

REVOKE_RESULT="$(curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SUPERADMIN_USERS_TOKEN" --data-urlencode "id=$CIARCHIVER_ID" \
  "$BASE/Admin/ToggleSuperAdmin")"
grep -q "Superadmin access revoked from ciarchiver" <<< "$REVOKE_RESULT" || { echo "Superadmin revocation did not complete."; exit 1; }
STALE_REVOKED_SESSION="$(curl --silent --output /dev/null --write-out '%{http_code} %{redirect_url}' --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" "$BASE/Admin/Organization")"
[[ "$STALE_REVOKED_SESSION" == 302* ]] || { echo "Revocation did not reject the old session: $STALE_REVOKED_SESSION"; exit 1; }
STALE_REVOKED_SESSION_NEXT="$(curl --silent --output /dev/null --write-out '%{http_code} %{redirect_url}' --cookie "$ARCHIVER_COOKIE_JAR" --cookie-jar "$ARCHIVER_COOKIE_JAR" "$BASE/Admin/Organization")"
[[ "$STALE_REVOKED_SESSION_NEXT" == 302*"/Account/Login"* ]] || { echo "Revocation did not clear the old session cookie: $STALE_REVOKED_SESSION_NEXT"; exit 1; }

LAST_SUPERADMIN_RESULT="$(curl --silent --show-error --fail --location --cookie "$COOKIE_JAR" --cookie-jar "$COOKIE_JAR" \
  --data-urlencode "__RequestVerificationToken=$SUPERADMIN_USERS_TOKEN" --data-urlencode "id=$CIADMIN_ID" \
  "$BASE/Admin/ToggleSuperAdmin")"
grep -q "The last active Superadmin cannot be demoted" <<< "$LAST_SUPERADMIN_RESULT" || { echo "The last active Superadmin was not protected."; exit 1; }

SETUP_STATUS="$(curl --silent --output /dev/null --write-out '%{http_code}' --cookie "$COOKIE_JAR" "$BASE/Setup")"
[[ "$SETUP_STATUS" == "302" ]] || { echo "Setup endpoint was not closed after completion (HTTP $SETUP_STATUS)."; exit 1; }
echo "First-run setup, Superadmin governance, reference numbering, PDF generation, custom role permissions, role-assignment escalation prevention, financial-year reference numbering, sequential and concurrent counter increments, department/showroom intersection, server-side create/edit scope and archive/restore scope passed."
umask 077
cat > .env <<EOF
POSTGRES_ADMIN_PASSWORD=$POSTGRES_ADMIN_PASSWORD
LETTERVAULT_DB_PASSWORD=$LETTERVAULT_DB_PASSWORD
LETTERVAULT_COMPANY_NAME=$LETTERVAULT_COMPANY_NAME
LETTERVAULT_SETUP_TOKEN=$LETTERVAULT_SETUP_TOKEN
LETTERVAULT_QUESTPDF_LICENSE=$LETTERVAULT_QUESTPDF_LICENSE
LETTERVAULT_PORT=$LETTERVAULT_PORT
LETTERVAULT_BIND_ADDRESS=$LETTERVAULT_BIND_ADDRESS
EOF
chmod 600 .env
export LETTERVAULT_BACKUP_DIR="$RUNNER_TEMP/lettervault-backups"
# Exercise the same read-only deployment inventory against the actual Compose
# containers before the coordinated recovery test.
bash scripts/check-deployment.sh
bash ./backup.sh
BACKUP_DIR="$(find "$LETTERVAULT_BACKUP_DIR" -mindepth 1 -maxdepth 1 -type d | sort | tail -n1)"
[[ -s "$BACKUP_DIR/postgres.dump" && -s "$BACKUP_DIR/letters.tar.gz" && -s "$BACKUP_DIR/branding.tar.gz" && -s "$BACKUP_DIR/env.backup" ]] || { echo "Coordinated backup did not produce all three data artifacts."; exit 1; }
(cd "$BACKUP_DIR" && sha256sum -c SHA256SUMS)
printf 'RESTORE LETTERVAULT BACKUP\n' | bash ./restore.sh "$BACKUP_DIR"
RESTORED_LOGIN_STATUS="$(curl --silent --output /dev/null --write-out '%{http_code}' "$BASE/Account/Login")"
[[ "$RESTORED_LOGIN_STATUS" == "200" ]] || { echo "Application did not recover after restore (HTTP $RESTORED_LOGIN_STATUS)."; docker compose logs --tail=100 lettervault postgres; exit 1; }
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE$CONTENT_IMAGE_URL" -o "$PDF_AFTER_FILE"
cmp -s "$LETTERHEAD_PNG" "$PDF_AFTER_FILE" || { echo "Uploaded content image did not survive volume restore."; exit 1; }
curl --silent --show-error --fail --cookie "$COOKIE_JAR" "$BASE/Letters/Pdf/$LETTER_ID" -o "$PDF_AFTER_FILE"
PDF_SHA_RESTORED="$(sha256sum "$PDF_AFTER_FILE" | cut -d' ' -f1)"
[[ "$PDF_SHA_RESTORED" == "$PDF_SHA_REGENERATED" ]] || { echo "Approved PDF did not survive backup/restore byte-for-byte."; exit 1; }
docker compose exec -T lettervault sh -c 'test -f "$LETTERVAULT_BRANDING_PATH/$1"' sh "$SNAPSHOT_ASSET" || { echo "Approved letterhead artwork did not survive backup/restore."; exit 1; }
RESTORED_LETTER_COUNT="$(docker compose exec -T postgres psql -U postgres -d lettervault -tAc 'SELECT count(*) FROM "Letters"' | tr -d '[:space:]')"
[[ "$RESTORED_LETTER_COUNT" -ge "1" ]] || { echo "Database records were not preserved by backup/restore."; exit 1; }
echo "Coordinated PostgreSQL, PDF and branding backup/restore round trip passed."
