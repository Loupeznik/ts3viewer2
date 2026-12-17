#!/usr/bin/env bash
#
# Runs the backend test suite inside the .NET 10 SDK container, so no local .NET 10 runtime is needed.
# The sources are copied into the container so host build output is never touched.
# libmagic is installed because the file upload tests sniff MIME types with it.
#
# Usage:
#   ./scripts/test-backend.sh                 # run all backend tests
#   ./scripts/test-backend.sh --filter-class "*UserTests"   # extra arguments are passed to `dotnet test`
#
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SDK_IMAGE="mcr.microsoft.com/dotnet/sdk:10.0-alpine"

if ! command -v docker >/dev/null 2>&1; then
    echo "Error: docker is required to run the backend tests" >&2
    exit 1
fi

docker run --rm \
    -v "$REPO_ROOT/src:/mnt/src:ro" \
    -v ts3viewer2-nuget-cache:/root/.nuget/packages \
    "$SDK_IMAGE" \
    sh -c 'apk add --no-cache libmagic rsync >/dev/null \
        && ln -sf /usr/lib/libmagic.so.1 /usr/lib/libmagic-1.so \
        && rsync -a --exclude bin --exclude obj --exclude node_modules --exclude DZarsky.TS3Viewer2.Web /mnt/src/ /work/ \
        && cd /work \
        && dotnet test --project DZarsky.TS3Viewer2.Api.Tests/DZarsky.TS3Viewer2.Api.Tests.csproj "$@"' -- "$@"
