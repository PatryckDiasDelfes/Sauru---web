#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$ROOT_DIR"

if ! command -v flutter >/dev/null 2>&1; then
  echo "Erro: Flutter não foi encontrado no PATH." >&2
  exit 1
fi

# Gera somente a plataforma Android. Não altera a implementação Flutter
# compartilhada nem cria scaffolding iOS, desktop ou Web.
flutter create \
  --platforms=android \
  --org br.com.sauru \
  --project-name sauru \
  --no-pub \
  .

test -f android/gradlew
test -f android/app/build.gradle.kts
test -f android/app/src/main/AndroidManifest.xml

echo "Estrutura Android gerada e validada."
