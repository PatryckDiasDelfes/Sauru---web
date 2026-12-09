#!/usr/bin/env bash
set -euo pipefail

DRIFT_RELEASE="drift-2.35.4"
BASE_URL="https://github.com/simolus3/drift/releases/download/${DRIFT_RELEASE}"

curl --fail --location --silent --show-error "${BASE_URL}/sqlite3.wasm" --output web/sqlite3.wasm
curl --fail --location --silent --show-error "${BASE_URL}/drift_worker.js" --output web/drift_worker.js

echo "Drift Web assets preparados em web/."
