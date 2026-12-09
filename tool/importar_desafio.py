"""Gera o asset do SAURU a partir do ZIP remontado do Desafio 11."""
import csv
import io
import json
import sys
import zipfile
from pathlib import Path

# O kit alerta que os três últimos meses do SIH estão incompletos.
ULTIMO_MES = "2026-06"
PRIMEIRO_MES = "2025-07"
ASSET = Path(__file__).resolve().parents[1] / "assets" / "desafio11.json"

with zipfile.ZipFile(sys.argv[1]) as archive:
    def rows(name):
        with archive.open(f"Nova pasta/dados/{name}.csv") as member:
            yield from csv.DictReader(io.TextIOWrapper(member, encoding="utf-8-sig"))

    geometry = json.loads(archive.read("Nova pasta/dados/malha_municipios_sc.geojson"))

    cities = {
        row["cod_ibge6"]: {
            "code": row["cod_ibge6"], "name": row["municipio"],
            "region": row["regiao_saude"], "admissions": {},
            "beds": None, "equipment": None, "patientDays": None,
        }
        for row in rows("municipios")
    }
    for row in rows("internacoes_mensal"):
        city = cities.get(row["cod_mun_internacao"])
        month = row["mes_internacao"]
        if city is not None and PRIMEIRO_MES <= month <= ULTIMO_MES:
            admissions = city["admissions"]
            admissions[month] = admissions.get(month, 0) + int(row["internacoes"])
            if month == ULTIMO_MES:
                city["patientDays"] = (city["patientDays"] or 0) + int(row["pacientes_dia"])
    distances = {code: {} for code in cities}
    for row in rows("distancias"):
        origin, destination = row["origem"], row["destino"]
        if origin in cities and destination in cities:
            distances[origin][destination] = float(row["distancia_km"])
    flows = {code: {} for code in cities}
    for row in rows("fluxo_pacientes"):
        origin = row["cod_mun_residencia"]
        destination = row["cod_mun_internacao"]
        if row["mes_internacao"] == ULTIMO_MES and origin in cities and destination in cities:
            flow = flows[origin]
            flow[destination] = flow.get(destination, 0) + int(row["internacoes"])
    for source, metric, column in [
        ("leitos_mensal", "beds", "qt_sus"),
        ("equipamentos_mensal", "equipment", "qt_existente_sus"),
    ]:
        for row in rows(source):
            city = cities.get(row["cod_ibge6"])
            if city is not None and row["competencia"] == ULTIMO_MES:
                city[metric] = (city[metric] or 0) + int(row[column])

if len(cities) != 295 or not all(
    any(city[column] for city in cities.values())
    for column in ("admissions", "beds", "equipment")
):
    raise ValueError("Cobertura do kit insuficiente para gerar a base local.")
ASSET.write_text(json.dumps({
    "firstMonth": PRIMEIRO_MES, "lastMonth": ULTIMO_MES,
    "cities": sorted(cities.values(), key=lambda city: city["name"]),
}, ensure_ascii=False, separators=(",", ":")) + "\n", encoding="utf-8")

boundaries = {
    feature["properties"]["codarea"][:6]: feature["geometry"]
    for feature in geometry["features"]
}
if boundaries.keys() != cities.keys():
    raise ValueError("A malha e o cadastro municipal têm códigos diferentes.")
ASSET.with_name("malha_sc.json").write_text(
    json.dumps(boundaries, separators=(",", ":")) + "\n", encoding="utf-8"
)

ASSET.with_name("planejamento_sc.json").write_text(
    json.dumps({"month": ULTIMO_MES, "distances": distances, "flows": flows},
               separators=(",", ":")) + "\n", encoding="utf-8"
)
