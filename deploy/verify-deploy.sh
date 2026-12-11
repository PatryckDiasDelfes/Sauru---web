#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."
export REGISTRY=sauru-verify
export TAG="check-$(git rev-parse --short HEAD)-$$"
export DB_HOST=db DB_NAME=sauru DB_USER=sauru DB_SSL_MODE=Disable
export DB_PASSWORD=sauru-ci-test-db-password
export JWT_KEY=sauru-ci-test-signing-key-minimum-32-bytes
export MANAGER_PASSWORD=SauruVerify@2026
export SAURU_WEB_BIND=127.0.0.1 SAURU_WEB_PORT="${SAURU_VERIFY_PORT:-19080}"
export SAURU_DEPLOY_SUBNET=172.30.36.0/24

compose=(docker compose -p "sauru-deploy-check-$$"
  -f deploy/docker-compose.prod.yml -f deploy/docker-compose.api.yml
  -f deploy/docker-compose.verify.yml)

cleanup() {
  local code=$?
  trap - EXIT
  if (( code != 0 )); then
    "${compose[@]}" logs --tail 80 || true
  fi
  "${compose[@]}" down --remove-orphans || true
  exit "$code"
}

bash -n deploy/deploy.sh
"${compose[@]}" config --quiet
bash deploy/build-images.sh
trap cleanup EXIT
"${compose[@]}" up --no-build -d --wait --wait-timeout 180

"${PYTHON:-python3}" - "http://127.0.0.1:$SAURU_WEB_PORT" <<'PY'
import json
import os
import sys
from pathlib import Path
from urllib.request import Request, urlopen

base = sys.argv[1]
headers = {}


def get(path, body=None):
    data = None if body is None else json.dumps(body).encode()
    request = Request(base + path, data=data, headers={"Content-Type": "application/json", **headers})
    with urlopen(request, timeout=15) as response:
        value = response.read()
        return json.loads(value) if path.startswith("/api/") else value


page = get("/")
assert b"<title>SAURU" in page and b"flutter_bootstrap.js" in page
health = get("/api/health")
assert health["status"] == health["database"] == "ok" and health["data_loaded"]

token = get("/api/auth/login", {"login": "gestor.regional", "password": os.environ["MANAGER_PASSWORD"]})["token"]
headers["Authorization"] = f"Bearer {token}"
scope = "bedType=uti_adulto&month=2026-06"
manifest = json.loads(Path("tests/Sauru.Api.Tests/Fixtures/DemoData/manifest.json").read_text(encoding="utf-8"))
expected = sum(data["expected_records"] for data in manifest["datasets"].values())
governance = get(f"/api/data/governance?{scope}&regionId=42008")
assert governance["total_registros_carregados"] == expected
assert len(governance["fontes"]) == len(manifest["datasets"])
assert all(source["tipo"] == "Sintético" for source in governance["fontes"])

overview = get(f"/api/regions/42008/overview?{scope}")
assert {city["municipio_id"] for city in overview["municipios"]} == {"420360", "420900"}
assert overview["kpis"]["leitos_totais"] == 50
assert overview["kpis"]["taxa_ocupacao"] == 70
assert overview["kpis"]["alertas_criticos"] == 1


def simulate(origin, destination):
    return get("/api/simulations/transfer", {
        "origem_id": origin,
        "destino_id": destination,
        "tipo_leito": "uti_adulto",
        "qtd_leitos": 2,
        "mes_referencia": "2026-06",
    })


forward = simulate("420360", "420900")
window = forward["janela_projetada"]
assert forward["viavel"] and window["leitos_dia_remanejados"] == 62
assert window["origem_sai_da_faixa_critica"] and window["destino_abaixo_do_limite"]
reverse = simulate("420900", "420360")
assert not reverse["viavel"] and reverse["motivo_bloqueio"]
assert reverse["janela_projetada"]["destino_depois"]["pressao_percentual"] > 85
print(f"Dashboard, login and provenance of {expected} synthetic records verified via Nginx.")
print("Viable scenario and blockage above 85% confirmed.")
PY
