import { describe, expect, it } from "vitest";
import { forecastDemand } from "./forecastService";
import { getMunicipalityByName } from "../../data/demo/municipalities";

describe("forecastDemand", () => {
  it("returns the requested horizon and non-negative sensitivity bounds", () => {
    const result = forecastDemand(getMunicipalityByName("Lages"), 8);
    expect(result.points).toHaveLength(8);
    for (const point of result.points) {
      expect(point.lowerBound).toBeGreaterThanOrEqual(0);
      expect(point.lowerBound).toBeLessThanOrEqual(point.expected);
      expect(point.expected).toBeLessThanOrEqual(point.upperBound);
    }
  });

  it("detects when a positive-trend scenario crosses the capacity reference", () => {
    const result = forecastDemand(getMunicipalityByName("Lages"), 8);
    expect(result.firstPressureWeek).not.toBeNull();
    expect(result.potentialExcess).toBeGreaterThan(0);
  });

  it("does not invent a future peak for a declining-trend fixture", () => {
    const result = forecastDemand(getMunicipalityByName("Florianópolis"), 12);
    expect(result.peakWeek).toBe(0);
    expect(result.peakDemand).toBe(result.currentDemand);
  });
});
