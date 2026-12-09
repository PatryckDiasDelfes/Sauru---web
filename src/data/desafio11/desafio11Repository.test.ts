import { describe, expect, it } from "vitest";
import {
  getAdmissionsSeries,
  getDesafio11Coverage,
  getDesafio11Municipality,
  getDesafio11Municipalities,
  getDesafio11Period,
  getDesafio11SourceCatalog,
  getDistanceKm,
  getHistoricalPatientFlows,
  getMunicipalityGeometry,
} from "./desafio11Repository";

describe("Desafio 11 local dataset", () => {
  it("loads the 295 municipalities and the 23-source catalog", () => {
    expect(getDesafio11Municipalities()).toHaveLength(295);
    expect(getDesafio11SourceCatalog()).toHaveLength(23);
    expect(getDesafio11Coverage().municipalitiesWithEquipment).toBe(295);
  });
  it("preserves missing values instead of converting them to zero", () => {
    const series = getAdmissionsSeries("420005");
    expect(series).toHaveLength(12);
    expect(series.every((point) => point.value === null)).toBe(true);
    expect(getDesafio11Municipality("420005")?.beds).toBeNull();
  });
  it("exposes historical admissions, boundaries and planning references", () => {
    expect(getAdmissionsSeries("420010").some((point) => point.value !== null)).toBe(true);
    expect(getMunicipalityGeometry("420010")?.type).toBe("Polygon");
    expect(getDistanceKm("420005", "420010")).toBe(174.3);
    expect(Object.keys(getHistoricalPatientFlows("420005")).length).toBeGreaterThan(0);
    expect(getDesafio11Period()).toEqual({
      firstMonth: "2025-07", lastMonth: "2026-06", planningMonth: "2026-06",
    });
  });
});
