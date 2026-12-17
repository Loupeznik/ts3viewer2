#!/usr/bin/env bash
#
# Stops the local end-to-end stack.
#
# Usage:
#   ./scripts/e2e-down.sh          # stop containers, keep data volumes
#   ./scripts/e2e-down.sh --purge  # also delete the TeamSpeak and API data volumes
#
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
export COMPOSE_PROJECT_NAME="ts3viewer2"

if ! command -v docker >/dev/null 2>&1; then
    echo "Error: docker is required" >&2
    exit 1
fi

cd "$REPO_ROOT"

if [[ "${1:-}" == "--purge" ]]; then
    docker compose down --volumes
else
    docker compose down
fi
