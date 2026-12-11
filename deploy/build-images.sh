#!/usr/bin/env bash
set -euo pipefail
: "${REGISTRY:?Define REGISTRY}" "${TAG:?Define TAG}"

cd "$(dirname "${BASH_SOURCE[0]}")/.."
docker build -f Dockerfile.web -t "$REGISTRY/sauru-web:$TAG" .
docker build -f src/Sauru.Api/Dockerfile -t "$REGISTRY/sauru-api:$TAG" .
