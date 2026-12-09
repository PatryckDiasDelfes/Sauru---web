import type { DataProvenance, HealthObservation } from "../../domain/models/healthObservation";

export interface CsvImportIssue {
  row: number;
  reason: string;
}

export interface CsvImportResult {
  observations: HealthObservation[];
  issues: CsvImportIssue[];
  headers: string[];
  delimiter: "," | ";" | "\t";
}

function detectDelimiter(headerLine: string): CsvImportResult["delimiter"] {
  const candidates: CsvImportResult["delimiter"][] = [",", ";", "\t"];
  return candidates
    .map((delimiter) => ({
      delimiter,
      count: headerLine.split(delimiter).length,
    }))
    .sort((a, b) => b.count - a.count)[0]?.delimiter ?? ",";
}

function parseRows(content: string, delimiter: string): string[][] {
  const rows: string[][] = [];
  let row: string[] = [];
  let cell = "";
  let quoted = false;

  for (let index = 0; index < content.length; index += 1) {
    const character = content[index];

    if (character === '"') {
      if (quoted && content[index + 1] === '"') {
        cell += '"';
        index += 1;
      } else {
        quoted = !quoted;
      }
    } else if (character === delimiter && !quoted) {
      row.push(cell.trim());
      cell = "";
    } else if ((character === "\n" || character === "\r") && !quoted) {
      if (character === "\r" && content[index + 1] === "\n") index += 1;
      row.push(cell.trim());
      if (row.some((value) => value.length > 0)) rows.push(row);
      row = [];
      cell = "";
    } else {
      cell += character;
    }
  }

  row.push(cell.trim());
  if (row.some((value) => value.length > 0)) rows.push(row);
  return rows;
}

function normalizeHeader(value: string): string {
  return value
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "_")
    .replace(/^_|_$/g, "");
}

function findColumn(headers: string[], aliases: string[]): number {
  return headers.findIndex((header) => aliases.includes(header));
}

function parseBrazilianNumber(value: string): number {
  const normalized = value.trim().replace(/\s/g, "");
  const brazilian = normalized.includes(",")
    ? normalized.replace(/\./g, "").replace(",", ".")
    : /^-?\d{1,3}(\.\d{3})+$/.test(normalized)
      ? normalized.replace(/\./g, "")
      : normalized;
  return Number(brazilian);
}

/**
 * Normaliza CSV agregado para o contrato de HealthObservation.
 * Não tenta adivinhar cabeçalhos ausentes: exige código IBGE, indicador,
 * valor e competência. A fonte permanece declarada na proveniência.
 */
export function importObservationsCsv(
  content: string,
  fileName: string,
  extractedAt = new Date().toISOString(),
): CsvImportResult {
  const cleanContent = content.replace(/^\uFEFF/, "");
  const firstLine = cleanContent.split(/\r?\n/, 1)[0] ?? "";
  const delimiter = detectDelimiter(firstLine);
  const rows = parseRows(cleanContent, delimiter);

  if (rows.length < 2) {
    return { observations: [], issues: [{ row: 1, reason: "O CSV precisa conter cabeçalho e ao menos uma linha." }], headers: [], delimiter };
  }

  const headers = (rows[0] ?? []).map(normalizeHeader);
  const codeIndex = findColumn(headers, ["codigo_ibge", "cod_ibge", "municipio_ibge", "co_municipio", "ibge"]);
  const indicatorIndex = findColumn(headers, ["indicador", "nome_indicador", "agravo", "doenca"]);
  const valueIndex = findColumn(headers, ["valor", "quantidade", "casos", "internacoes", "qtd"]);
  const unitIndex = findColumn(headers, ["unidade", "unit"]);
  const periodIndex = findColumn(headers, ["competencia", "periodo", "data_referencia", "ano_mes", "semana_epidemiologica"]);
  const sourceIndex = findColumn(headers, ["fonte", "source"]);
  const datasetIndex = findColumn(headers, ["dataset", "conjunto", "base"]);

  const requiredColumns: Array<[string, number]> = [
    ["código IBGE", codeIndex],
    ["indicador", indicatorIndex],
    ["valor", valueIndex],
    ["competência/período", periodIndex],
  ];
  const missing = requiredColumns
    .filter(([, index]) => index < 0)
    .map(([name]) => name);

  if (missing.length > 0) {
    return {
      observations: [],
      issues: [{ row: 1, reason: `Cabeçalhos obrigatórios ausentes: ${missing.join(", ")}.` }],
      headers: rows[0] ?? [],
      delimiter,
    };
  }

  const provenance: DataProvenance = {
    sourceId: "user-supplied-csv",
    sourceName: "Arquivo informado pelo usuário",
    dataset: fileName,
    extractedAt,
    referencePeriod: "Período informado por linha",
  };
  const observations: HealthObservation[] = [];
  const issues: CsvImportIssue[] = [];
  const seen = new Set<string>();

  rows.slice(1).forEach((row, index) => {
    const line = index + 2;
    const municipalityCodeIbge = (row[codeIndex] ?? "").replace(/\D/g, "");
    const indicatorName = row[indicatorIndex] ?? "";
    const rawValue = row[valueIndex] ?? "";
    const value = parseBrazilianNumber(rawValue);
    const referencePeriod = row[periodIndex] ?? "";
    const unit = unitIndex >= 0 ? (row[unitIndex] ?? "") : "registros";

    if (!/^\d{7}$/.test(municipalityCodeIbge)) {
      issues.push({ row: line, reason: "Código IBGE deve conter exatamente 7 dígitos." });
      return;
    }
    if (!indicatorName.trim()) {
      issues.push({ row: line, reason: "Indicador não informado." });
      return;
    }
    if (!rawValue.trim() || !Number.isFinite(value) || value < 0) {
      issues.push({ row: line, reason: "Valor deve ser numérico e não negativo." });
      return;
    }
    if (!referencePeriod.trim()) {
      issues.push({ row: line, reason: "Competência/período não informado." });
      return;
    }

    const key = [municipalityCodeIbge, indicatorName.trim(), referencePeriod.trim()].join("|");
    if (seen.has(key)) {
      issues.push({ row: line, reason: "Registro duplicado para município, indicador e período." });
      return;
    }
    seen.add(key);

    observations.push({
      municipalityCodeIbge,
      indicatorCode: normalizeHeader(indicatorName),
      indicatorName: indicatorName.trim(),
      value,
      unit: unit.trim() || "registros",
      status: "observed",
      provenance: {
        ...provenance,
        sourceName: sourceIndex >= 0 ? (row[sourceIndex] || provenance.sourceName) : provenance.sourceName,
        dataset: datasetIndex >= 0 ? (row[datasetIndex] || fileName) : fileName,
        referencePeriod: referencePeriod.trim(),
      },
    });
  });

  return { observations, issues, headers: rows[0] ?? [], delimiter };
}
