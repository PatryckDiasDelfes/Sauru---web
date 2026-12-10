import type { HospitalRegistration } from "../../application/healthNetwork/healthNetworkRules";

export interface PlanningDemoHospital {
  hospital: HospitalRegistration;
  clinicalOccupied: number;
  icuOccupied: number;
}

/**
 * Nomes institucionais reais usados apenas como referência visual.
 * Identificadores, localização, região, capacidades e ocupações são dados fictícios de demonstração.
 * Os códigos numéricos abaixo são identificadores internos simulados, não números CNES.
 */
export const planningDemoHospitals: PlanningDemoHospital[] = [
  { hospital: { cnesCode: "9990001", municipalityCodeIbge: "4202404", healthRegionCode: "R1", healthRegionName: "Vale do Itajaí", name: "Hospital Santa Isabel", latitude: -26.9194, longitude: -49.0661, beds: { clinical: 100, adult_icu: 20 } }, clinicalOccupied: 90, icuOccupied: 18 },
  { hospital: { cnesCode: "9990002", municipalityCodeIbge: "4202404", healthRegionCode: "R1", healthRegionName: "Vale do Itajaí", name: "Hospital Santo Antônio", latitude: -26.9000, longitude: -49.0500, beds: { clinical: 100, adult_icu: 20 } }, clinicalOccupied: 50, icuOccupied: 8 },
  { hospital: { cnesCode: "9990003", municipalityCodeIbge: "4202404", healthRegionCode: "R1", healthRegionName: "Vale do Itajaí", name: "Hospital Unimed Blumenau", latitude: -27.0000, longitude: -49.1000, beds: { clinical: 100, adult_icu: 20 } }, clinicalOccupied: 70, icuOccupied: 14 },
  { hospital: { cnesCode: "9990004", municipalityCodeIbge: "4202404", healthRegionCode: "R1", healthRegionName: "Vale do Itajaí", name: "Hospital Misericórdia", latitude: -27.0800, longitude: -49.1500, beds: { clinical: 100, adult_icu: 20 } }, clinicalOccupied: 65, icuOccupied: 13 },
];
