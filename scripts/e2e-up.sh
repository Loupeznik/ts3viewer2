#!/usr/bin/env bash
#
# Starts the local end-to-end stack (TeamSpeak server, API, web) with Docker Compose and seeds test users.
#
# On first run it creates a .env file in the repository root with a random ServerQuery password and a new
# JWT signing key. Existing values in .env are kept.
#
# Seeded API users (passwords can be overridden with environment variables):
#   e2e-admin      SuperAdmin       E2E_ADMIN_PASSWORD      (default: e2e-admin-password)
#   e2e-moderator  ClientAdmin      E2E_MODERATOR_PASSWORD  (default: e2e-moderator-password)
#   e2e-plain      no permissions   E2E_PLAIN_PASSWORD      (default: e2e-plain-password)
# The react-app user gets the VITE_APP_SECRET from src/DZarsky.TS3Viewer2.Web/.env.development.
#
# Usage:
#   ./scripts/e2e-up.sh            # build and start the stack, then seed users
#   ./scripts/e2e-up.sh --no-build # start without rebuilding images
#
# Endpoints (bound to localhost only): web http://localhost:20801, API http://localhost:20800, ServerQuery localhost:10011
#
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
ENV_FILE="$REPO_ROOT/.env"
WEB_ENV_FILE="$REPO_ROOT/src/DZarsky.TS3Viewer2.Web/.env.development"
export COMPOSE_PROJECT_NAME="ts3viewer2"

ADMIN_PASSWORD="${E2E_ADMIN_PASSWORD:-e2e-admin-password}"
MODERATOR_PASSWORD="${E2E_MODERATOR_PASSWORD:-e2e-moderator-password}"
PLAIN_PASSWORD="${E2E_PLAIN_PASSWORD:-e2e-plain-password}"

BUILD_FLAG="--build"
if [[ "${1:-}" == "--no-build" ]]; then
    BUILD_FLAG=""
fi

require() {
    if ! command -v "$1" >/dev/null 2>&1; then
        echo "Error: $1 is required" >&2
        exit 1
    fi
}

env_value() {
    grep -E "^$1=" "$2" 2>/dev/null | tail -n 1 | cut -d '=' -f 2- || true
}

ensure_env_value() {
    local key="$1"
    local generator="$2"

    if [[ -z "$(env_value "$key" "$ENV_FILE")" ]]; then
        echo "Generating $key in .env"
        echo "$key=$($generator)" >> "$ENV_FILE"
    fi
}

random_password() {
    LC_ALL=C tr -dc 'A-Za-z0-9' < /dev/urandom | head -c 24
}

require docker
touch "$ENV_FILE"
ensure_env_value "TS3_QUERY_LOGIN" "echo serveradmin"
ensure_env_value "TS3_QUERY_TOKEN" random_password
ensure_env_value "SECURITY_JWT_KEY" "$REPO_ROOT/scripts/generate-jwk.sh"

APP_SECRET="$(env_value VITE_APP_SECRET "$WEB_ENV_FILE")"
if [[ -z "$APP_SECRET" ]]; then
    echo "Error: VITE_APP_SECRET is missing in $WEB_ENV_FILE" >&2
    exit 1
fi

cd "$REPO_ROOT"

# The API runs as the non-root "app" user (UID 1654) of the .NET images; volumes created by older root
# containers must be handed over to it first.
docker run --rm -v "${COMPOSE_PROJECT_NAME}_apidata:/data" alpine:3.22 chown -R 1654:1654 /data

echo "Starting the stack..."
# shellcheck disable=SC2086
docker compose up -d --wait $BUILD_FLAG

echo "Seeding users..."
docker run --rm -i \
    -v "${COMPOSE_PROJECT_NAME}_apidata:/data" \
    -e APP_SECRET="$APP_SECRET" \
    -e ADMIN_PASSWORD="$ADMIN_PASSWORD" \
    -e MODERATOR_PASSWORD="$MODERATOR_PASSWORD" \
    -e PLAIN_PASSWORD="$PLAIN_PASSWORD" \
    alpine:3.22 sh -s <<'SEED'
set -eu
apk add --no-cache sqlite apache2-utils >/dev/null

hash() {
    htpasswd -nbBC 10 user "$1" | cut -d ':' -f 2
}

seed_user() {
    sqlite3 /data/ts3viewer2.db <<SQL
INSERT OR IGNORE INTO Users (Login, Secret, Type, IsActive) VALUES ('$1', '', 1, 1);
UPDATE Users SET Secret = '$(hash "$2")', IsActive = 1 WHERE Login = '$1';
DELETE FROM UserRoles WHERE UserId = (SELECT Id FROM Users WHERE Login = '$1');
SQL
    if [ -n "${3:-}" ]; then
        sqlite3 /data/ts3viewer2.db "INSERT INTO UserRoles (UserId, Permission) SELECT Id, $3 FROM Users WHERE Login = '$1';"
    fi
}

sqlite3 /data/ts3viewer2.db "UPDATE Users SET Secret = '$(printf '%s' "$APP_SECRET" | sed "s/'/''/g")' WHERE Login = 'react-app';"
seed_user e2e-admin "$ADMIN_PASSWORD" 0
seed_user e2e-moderator "$MODERATOR_PASSWORD" 4
seed_user e2e-plain "$PLAIN_PASSWORD"
SEED

echo "Stack is ready: web http://localhost:20801, API http://localhost:20800"
