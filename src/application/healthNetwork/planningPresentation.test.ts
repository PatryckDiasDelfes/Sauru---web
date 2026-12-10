import { describe, expect, it } from "vitest";
import { buildPlanningReportCsv, buildPlanningReportRows, validatePlanningInputs } from "./planningPresentation";

const valid = {
  bedType: "clinical" as const,
  incomingBeds: 20,
  sourceOccupied: 90,
  sourceTotal: 100,
  candidateOccupancies: [50, 70, 65],
  candidateTotals: [100, 100, 100],
};

describe("planning presentation and interaction guards", () => {
  it("accepts a valid clinical or ICU scenario snapshot", () => {
    expect(validatePlanningInputs(valid)).toBeNull();
    expect(validatePlanningInputs({ ...valid, bedType: "adult_icu", sourceTotal: 20, sourceOccupied: 18, incomingBeds: 10, candidateTotals: [20, 20, 20], candidateOccupancies: [8, 14, 13] })).toBeNull();
  });

  it("rejects empty, fractional, negative and over-capacity patient counts", () => {
    for (const incomingBeds of [0, -1, 1.5, 91]) {
      expect(validatePlanningInputs({ ...valid, incomingBeds })).not.toBeNull();
    }
  });

  it("rejects invalid source occupancy and invalid candidate values", () => {
    expect(validatePlanningInputs({ ...valid, sourceOccupied: -1 })).toMatch(/origem/);
    expect(validatePlanningInputs({ ...valid, sourceOccupied: 101 })).toMatch(/origem/);
    expect(validatePlanningInputs({ ...valid, candidateOccupancies: [50, 101, 65] })).toMatch(/candidato 2/);
    expect(validatePlanningInputs({ ...valid, candidateOccupancies: [50, 65.5, 65] })).toMatch(/candidato 2/);
  });

  it("creates independent report rows without mutating the source", () => {
    const source = [{ hospital: "Hospital A", received: 10, before: 50, after: 60, total: 100, distanceKm: 4.25 }];
    const result = buildPlanningReportRows(source);
    expect(result).toEqual(source);
    expect(result[0]).not.toBe(source[0]);
  });

  it("exports an escaped semicolon-separated report including unallocated patients", () => {
    const csv = buildPlanningReportCsv([
      { hospital: 'Hospital "A"; unidade', received: 10, before: 50, after: 60, total: 100, distanceKm: 4.25 },
    ], "Leitos clínicos", 3);
    expect(csv).toContain('"Hospital ""A""; unidade"');
    expect(csv).toContain('"4,25"');
    expect(csv).toContain('"Pacientes sem destino";"Leitos clínicos";"3"');
  });
});
