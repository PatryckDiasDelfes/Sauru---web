import { describe, expect, it } from "vitest";
import {
  distanceKm,
  rankAllocationAlternatives,
  simulateAllocation,
} from "./allocationService";
import { demoMunicipalities, getMunicipalityByName } from "../../data/demo/municipalities";

const origin = getMunicipalityByName("Lages");
const destination = getMunicipalityByName("Florianópolis");

describe("allocation planning", () => {
  it("calculates symmetric geographic distances", () => {
    const forward = distanceKm(origin, destination);
    const reverse = distanceKm(destination, origin);
    expect(forward).toBeGreaterThan(0);
    expect(forward).toBeCloseTo(reverse, 5);
  });

  it("limits the transfer to the destination surplus after the safety reserve", () => {
    const scenario = simulateAllocation(origin, destination, 100, {
      respectCapacity: true,
      keepSafetyReserve: true,
      maxDistanceKm: 300,
    });
    expect(scenario.availableCapacity).toBe(62);
    expect(scenario.proposedTransfer).toBe(62);
    expect(scenario.feasible).toBe(true);
  });

  it("marks a scenario infeasible when it exceeds the distance limit", () => {
    const scenario = simulateAllocation(origin, destination, 42, {
      respectCapacity: true,
      keepSafetyReserve: true,
      maxDistanceKm: 50,
    });
    expect(scenario.feasible).toBe(false);
    expect(scenario.reasons.some((reason) => reason.includes("Distância supera"))).toBe(true);
  });

  it("ranks mathematically feasible alternatives before infeasible ones", () => {
    const alternatives = rankAllocationAlternatives(origin, demoMunicipalities, 42, {
      respectCapacity: true,
      keepSafetyReserve: true,
      maxDistanceKm: 250,
    });
    const firstInfeasible = alternatives.findIndex((item) => !item.feasible);
    if (firstInfeasible >= 0) {
      expect(alternatives.slice(firstInfeasible).every((item) => !item.feasible)).toBe(true);
    }
  });
});
