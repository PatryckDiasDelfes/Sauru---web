import { classifyOccupancy, occupancyPercent, type BedType, type OccupancyStatus } from "./healthNetworkRules";
import type { Desafio11City } from "../../data/desafio11/desafio11Repository";
import { planningDemoHospitals, type PlanningDemoHospital } from "../../data/healthNetwork/planningDemoData";

export interface DemoHospitalSnapshot {
  cnesCode: string;
  name: string;
  municipalityCodeIbge: string;
  healthRegionCode: string;
  healthRegionName: string;
  latitude: number;
  longitude: number;
  bedType: BedType;
  occupiedBeds: number;
  totalBeds: number;
  availableBeds: number;
  occupancyPercent: number;
  status: OccupancyStatus;
}

export interface DemoAlert {
  id: string;
  severity: "critical" | "attention";
  hospitalName: string;
  healthRegionName: string;
  bedType: BedType;
  occupancyPercent: number;
  occupiedBeds: number;
  totalBeds: number;
  message: string;
}

export interface RegionalAdmissionSummary {
  region: string;
  municipalities: number;
  municipalitiesWithRecords: number;
  totalAdmissions: number;
  latestAdmissions: number;
}

export interface PlanningIntent {
  request: string;
  goal: "below_85" | "at_75";
  bedType: BedType;
  confidence: "high" | "medium" | "low";
  interpretation: string;
  matchedSignals: string[];
}

export function createDemoHospitalSnapshot(
  demo: PlanningDemoHospital,
  bedType: BedType,
): DemoHospitalSnapshot | null {
  const totalBeds = demo.hospital.beds[bedType];
  if (!Number.isInteger(totalBeds) || totalBeds <= 0) return null;

  const occupiedBeds = bedType === "clinical" ? demo.clinicalOccupied : demo.icuOccupied;
  const status = classifyOccupancy(occupiedBeds, totalBeds);

  return {
    cnesCode: demo.hospital.cnesCode,
    name: demo.hospital.name,
    municipalityCodeIbge: demo.hospital.municipalityCodeIbge,
    healthRegionCode: demo.hospital.healthRegionCode,
    healthRegionName: demo.hospital.healthRegionName,
    latitude: demo.hospital.latitude,
    longitude: demo.hospital.longitude,
    bedType,
    occupiedBeds,
    totalBeds,
    availableBeds: totalBeds - occupiedBeds,
    occupancyPercent: occupancyPercent(occupiedBeds, totalBeds),
    status,
  };
}

export function getDemoHospitalSnapshots(bedType: BedType): DemoHospitalSnapshot[] {
  return planningDemoHospitals.flatMap((demo) => {
    const snapshot = createDemoHospitalSnapshot(demo, bedType);
    return snapshot ? [snapshot] : [];
  });
}

export function buildDemoAlerts(): DemoAlert[] {
  const alerts: DemoAlert[] = [];
  for (const bedType of ["clinical", "adult_icu"] as const) {
    for (const hospital of getDemoHospitalSnapshots(bedType)) {
      if (hospital.status === "normal") continue;
      alerts.push({
        id: hospital.cnesCode + ":" + bedType,
        severity: hospital.status,
        hospitalName: hospital.name,
        healthRegionName: hospital.healthRegionName,
        bedType,
        occupancyPercent: hospital.occupancyPercent,
        occupiedBeds: hospital.occupiedBeds,
        totalBeds: hospital.totalBeds,
        message: hospital.status === "critical"
          ? "Ocupação acima de 85%; avaliar o cenário e a capacidade regional."
          : "Ocupação entre 75% e 85%; acompanhar a evolução da capacidade.",
      });
    }
  }
  return alerts.sort((a, b) => {
    if (a.severity !== b.severity) return a.severity === "critical" ? -1 : 1;
    return b.occupancyPercent - a.occupancyPercent;
  });
}

export function summarizeAdmissionsByRegion(
  cities: readonly Desafio11City[],
  latestMonth: string,
): RegionalAdmissionSummary[] {
  const grouped = new Map<string, RegionalAdmissionSummary>();
  for (const city of cities) {
    const summary = grouped.get(city.region) ?? {
      region: city.region,
      municipalities: 0,
      municipalitiesWithRecords: 0,
      totalAdmissions: 0,
      latestAdmissions: 0,
    };
    const values = Object.values(city.admissions);
    summary.municipalities += 1;
    summary.municipalitiesWithRecords += values.length > 0 ? 1 : 0;
    summary.totalAdmissions += values.reduce((sum, value) => sum + value, 0);
    if (Object.prototype.hasOwnProperty.call(city.admissions, latestMonth)) {
      summary.latestAdmissions += city.admissions[latestMonth];
    }
    grouped.set(city.region, summary);
  }
  return [...grouped.values()].sort((a, b) => b.totalAdmissions - a.totalAdmissions);
}

/**
 * Lightweight intent parsing for the prototype. It is deliberately deterministic:
 * ambiguous requests are surfaced for human confirmation, never sent as real orders.
 */
export function parsePlanningIntent(request: string): PlanningIntent {
  const normalized = request.trim().toLocaleLowerCase("pt-BR").normalize("NFD").replace(/[\u0300-\u036f]/g, "");
  const matchedSignals: string[] = [];
  const asksFor75 = /\b(75|setenta e cinco)\b/.test(normalized) || /ate 75|abaixo de 75/.test(normalized);
  const goal = asksFor75 ? "at_75" : "below_85";
  if (asksFor75) matchedSignals.push("meta de ocupação de até 75%");
  else if (/85|critico|reduzir|diminuir|desafogar|aliviar/.test(normalized)) matchedSignals.push("redução da ocupação crítica para abaixo de 85%");

  const asksForIcu = /uti|terapia intensiva|intensiva/.test(normalized);
  const bedType: BedType = asksForIcu ? "adult_icu" : "clinical";
  if (asksForIcu) matchedSignals.push("leitos de UTI adulto");
  else if (/clinico|clinica|enfermaria/.test(normalized)) matchedSignals.push("leitos clínicos");

  const confidence: PlanningIntent["confidence"] =
    matchedSignals.length >= 2 ? "high" : matchedSignals.length === 1 ? "medium" : "low";
  const goalLabel = goal === "at_75" ? "buscar até 75% de ocupação" : "reduzir a origem para abaixo de 85%";
  const bedLabel = bedType === "adult_icu" ? "UTI adulto" : "leitos clínicos";
  const interpretation = "A proposta buscará " + goalLabel + " usando " + bedLabel +
    ". A origem, os destinos e a capacidade precisam ser conferidos no cenário demonstrativo.";
  return { request: request.trim(), goal, bedType, confidence, interpretation, matchedSignals };
}
