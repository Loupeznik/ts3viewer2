#!/usr/bin/env bash
#
# Prints a new base64 encoded RSA private key in JWK format, the value expected by Security:Jwt:Key.
# Uses the local Node.js when available, otherwise a throwaway Node.js container.
#
# Usage:
#   ./scripts/generate-jwk.sh
#   echo "SECURITY_JWT_KEY=$(./scripts/generate-jwk.sh)" >> .env
#
set -euo pipefail

NODE_SCRIPT='
const { generateKeyPairSync, randomUUID } = require("node:crypto");
const { privateKey } = generateKeyPairSync("rsa", { modulusLength: 2048 });
const jwk = { ...privateKey.export({ format: "jwk" }), alg: "RS256", use: "sig", kid: randomUUID() };
process.stdout.write(Buffer.from(JSON.stringify(jwk)).toString("base64"));
'

if command -v node >/dev/null 2>&1; then
    node -e "$NODE_SCRIPT"
elif command -v docker >/dev/null 2>&1; then
    docker run --rm node:24.24-alpine node -e "$NODE_SCRIPT"
else
    echo "Error: Node.js or Docker is required to generate a key" >&2
    exit 1
fi
