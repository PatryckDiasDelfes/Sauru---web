import type { Municipality } from "./municipality";

export type ObservationStatus = "observed" | "estimated" | "simulated";

export interface DataProvenance {
  sourceId: string;
  sourceName: string;
  dataset: string;
  extractedAt: string;
  referencePeriod: string;
}

export interface HealthObservation {
  municipalityCodeIbge: string;
  indicatorCode: string;
  indicatorName: string;
  value: number;
  unit: string;
  status: ObservationStatus;
  provenance: DataProvenance;
  completenessRatio?: number;
}

export interface ResourceCapacitySnapshot {
  municipalityCodeIbge: string;
  resourceType: "beds" | "equipment" | "professionals" | "service";
  specialty?: string;
  unit: string;
  installedQuantity: number;
  operationalQuantity: number | null;
  availableQuantity: number | null;
  referenceDate: string;
  provenance: DataProvenance;
}

/** Helper de contrato: impede confundir cadastro instalado com disponibilidade. */
export function hasVerifiedAvailability(
  snapshot: ResourceCapacitySnapshot,
): boolean {
  return snapshot.operationalQuantity !== null &&
    snapshot.availableQuantity !== null;
}
