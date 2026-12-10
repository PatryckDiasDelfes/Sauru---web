import type { BedType } from "./healthNetworkRules";

export interface PlanningInputSnapshot {
  bedType: BedType;
  incomingBeds: number;
  sourceOccupied: number;
  sourceTotal: number;
  candidateOccupancies: number[];
  candidateTotals: number[];
}

export function validatePlanningInputs(input: PlanningInputSnapshot): string | null {
  if (!Number.isInteger(input.sourceTotal) || input.sourceTotal <= 0) return "A capacidade total do hospital de origem precisa ser um inteiro maior que zero.";
  if (!Number.isInteger(input.sourceOccupied) || input.sourceOccupied < 0 || input.sourceOccupied > input.sourceTotal) {
    return "A ocupação da origem deve ser um número inteiro entre zero e a capacidade total.";
  }
  if (!Number.isInteger(input.incomingBeds) || input.incomingBeds < 1) return "Informe uma quantidade inteira de pacientes maior que zero.";
  if (input.incomingBeds > input.sourceOccupied) return "A quantidade a transferir não pode superar os pacientes ocupados na origem.";
  if (input.candidateOccupancies.length !== input.candidateTotals.length) return "Não foi possível validar todos os hospitais candidatos.";
  for (let index = 0; index < input.candidateTotals.length; index += 1) {
    const occupied = input.candidateOccupancies[index];
    const total = input.candidateTotals[index];
    if (!Number.isInteger(total) || total <= 0 || !Number.isInteger(occupied) || occupied < 0 || occupied > total) {
      return `A ocupação do hospital candidato ${index + 1} deve ser um inteiro entre zero e a capacidade total.`;
    }
  }
  return null;
}

export interface PlanningReportRow {
  hospital: string;
  received: number;
  before: number;
  after: number;
  total: number;
  distanceKm: number | null;
}

export function buildPlanningReportRows(rows: PlanningReportRow[]): PlanningReportRow[] {
  return rows.map((row) => ({ ...row }));
}

export function buildPlanningReportCsv(rows: PlanningReportRow[], bedTypeLabel: string, unallocated: number): string {
  const data = [
    ["Hospital", "Tipo de leito", "Recebidos", "Ocupados antes", "Ocupados depois", "Capacidade total", "Distância em linha reta (km)"],
    ...rows.map((row) => [row.hospital, bedTypeLabel, String(row.received), String(row.before), String(row.after), String(row.total), row.distanceKm === null ? "" : row.distanceKm.toFixed(2).replace(".", ",")]),
    ["Pacientes sem destino", bedTypeLabel, String(unallocated), "", "", "", ""],
  ];
  return data.map((row) => row.map((cell) => '"' + String(cell).replace(/"/g, '""') + '"').join(";")).join("\r\n");
}


export type AutomaticPlanningGoal = "below_85" | "at_75";

/**
 * Returns the minimum number of occupied beds that must leave the origin
 * to reach the selected occupancy target. This is a deterministic prototype
 * rule, not a clinical or regulatory decision.
 */
export function calculateAutomaticTransferQuantity(
  sourceOccupied: number,
  sourceTotal: number,
  goal: AutomaticPlanningGoal,
): number {
  if (!Number.isInteger(sourceTotal) || sourceTotal <= 0) {
    throw new Error("A capacidade total da origem deve ser um inteiro maior que zero.");
  }
  if (!Number.isInteger(sourceOccupied) || sourceOccupied < 0 || sourceOccupied > sourceTotal) {
    throw new Error("A ocupação da origem deve ser um inteiro entre zero e a capacidade total.");
  }
  const targetOccupied = goal === "at_75"
    ? Math.floor(sourceTotal * 0.75)
    : Math.ceil(sourceTotal * 0.85) - 1;
  return Math.max(0, sourceOccupied - targetOccupied);
}
