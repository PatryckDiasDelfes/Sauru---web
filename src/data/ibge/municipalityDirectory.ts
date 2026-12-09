export interface IbgeMunicipality {
  codeIbge: string;
  name: string;
}

const SANTA_CATARINA_MUNICIPALITIES_URL =
  "https://servicodados.ibge.gov.br/api/v1/localidades/estados/42/municipios";

/** Consulta a dimensão territorial oficial do IBGE para Santa Catarina (UF 42). */
export async function fetchSantaCatarinaMunicipalities(
  fetcher: typeof fetch = fetch,
): Promise<IbgeMunicipality[]> {
  const response = await fetcher(SANTA_CATARINA_MUNICIPALITIES_URL);
  if (!response.ok) {
    throw new Error(`IBGE respondeu com HTTP ${response.status}.`);
  }

  const payload: unknown = await response.json();
  if (!Array.isArray(payload)) {
    throw new Error("Resposta do IBGE não contém uma lista de municípios.");
  }

  const municipalities = new Map<string, IbgeMunicipality>();
  for (const item of payload) {
    if (typeof item !== "object" || item === null) continue;
    const record = item as { id?: unknown; nome?: unknown };
    if (typeof record.id !== "number" || !Number.isInteger(record.id)) continue;
    if (typeof record.nome !== "string" || !record.nome.trim()) continue;

    const codeIbge = String(record.id).padStart(7, "0");
    if (!/^42\d{5}$/.test(codeIbge)) continue;
    municipalities.set(codeIbge, { codeIbge, name: record.nome.trim() });
  }

  if (municipalities.size === 0) {
    throw new Error("O IBGE não retornou municípios válidos para Santa Catarina.");
  }

  return [...municipalities.values()].sort((a, b) =>
    a.name.localeCompare(b.name, "pt-BR"),
  );
}
