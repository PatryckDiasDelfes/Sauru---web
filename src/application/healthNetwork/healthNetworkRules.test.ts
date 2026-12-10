import { describe, expect, it } from "vitest";
import {
  buildHospitalAlerts,
  classifyOccupancy,
  distanceKm,
  distributePatientsAcrossHospitals,
  forecastMunicipalityNext7Days,
  occupancyPercent,
  suggestHospitalDestinations,
  validateHospitalRegistration,
  type HospitalOccupancy,
  type HospitalRegistration,
} from "./healthNetworkRules";

const makeHospital = (cnesCode: string, latitude: number, beds = 100, region = "R1"): HospitalRegistration => ({
  cnesCode,
  municipalityCodeIbge: "4202404",
  healthRegionCode: region,
  healthRegionName: "Vale do Itajaí",
  name: "Hospital " + cnesCode,
  latitude,
  longitude: -49,
  beds: { clinical: beds, adult_icu: 20 },
});

const makeOccupancy = (
  hospital: HospitalRegistration,
  occupiedBeds: number,
  bedType: "clinical" | "adult_icu" = "clinical",
): HospitalOccupancy => ({
  hospital,
  bedType,
  occupiedBeds,
  observedAt: "2026-12-09T10:00:00-03:00",
});

describe("SAURU hospital network business rules", () => {
  it("validates CNES, IBGE and mandatory health region", () => {
    expect(() => validateHospitalRegistration(makeHospital("123", 0))).toThrow(/CNES/);
    expect(() => validateHospitalRegistration({ ...makeHospital("1234567", 0), healthRegionCode: "" })).toThrow(/região de saúde/);
    expect(() => validateHospitalRegistration(makeHospital("1234567", 0))).not.toThrow();
  });

  it("classifies occupancy with exact 75% and 85% boundaries", () => {
    expect(classifyOccupancy(74, 100)).toBe("normal");
    expect(classifyOccupancy(75, 100)).toBe("attention");
    expect(classifyOccupancy(85, 100)).toBe("attention");
    expect(classifyOccupancy(86, 100)).toBe("critical");
    expect(occupancyPercent(75, 100)).toBe(75);
  });

  it("never accepts actual occupied beds above the CNES total", () => {
    expect(() => classifyOccupancy(101, 100)).toThrow(/superar/);
    expect(() => classifyOccupancy(0, 0)).toThrow(/sem leitos totais/);
  });

  it("forecasts the next seven days from two matching historical periods and recent trend", () => {
    const result = forecastMunicipalityNext7Days({
      municipalityCodeIbge: "4202404",
      periodStart: "2026-12-10",
      calculatedAt: "2026-12-09T20:00:00-03:00",
      comparableYears: [
        { year: 2024, dailyAdmissions: [2, 2, 2, 2, 2, 2, 2] },
        { year: 2025, dailyAdmissions: [4, 4, 4, 4, 4, 4, 4] },
      ],
      recentTrend: { recent28DayAdmissions: 56, previous28DayAdmissions: 28 },
    });
    expect(result.available).toBe(true);
    if (!result.available) return;
    expect(result.forecast.expectedAdmissions).toBe(42);
    expect(result.forecast.periodStart).toBe("2026-12-10");
    expect(result.forecast.periodEnd).toBe("2026-12-16");
    expect(result.forecast.calculatedAt).toBe("2026-12-09T20:00:00-03:00");
  });

  it("does not publish a forecast without two years or a calculable recent trend", () => {
    const base = {
      municipalityCodeIbge: "4202404",
      periodStart: "2026-12-10",
      calculatedAt: "2026-12-09T20:00:00-03:00",
      comparableYears: [{ year: 2025, dailyAdmissions: [1, 1, 1, 1, 1, 1, 1] }],
      recentTrend: { recent28DayAdmissions: 10, previous28DayAdmissions: 5 },
    };
    expect(forecastMunicipalityNext7Days(base).available).toBe(false);
    expect(forecastMunicipalityNext7Days({
      ...base,
      comparableYears: [
        { year: 2024, dailyAdmissions: [1, 1, 1, 1, 1, 1, 1] },
        { year: 2025, dailyAdmissions: [1, 1, 1, 1, 1, 1, 1] },
      ],
      recentTrend: { recent28DayAdmissions: 5, previous28DayAdmissions: 0 },
    }).available).toBe(false);
  });

  it("alerts hospitals when current occupancy is critical or a supplied projection is critical", () => {
    const currentCritical = makeOccupancy(makeHospital("1111111", 0), 86);
    const forecastCritical = {
      ...makeOccupancy(makeHospital("2222222", 1), 60),
      projectedOccupiedBeds: 90,
      projectionCalculatedAt: "2026-12-09T20:00:00-03:00",
    };
    const alerts = buildHospitalAlerts([
      makeOccupancy(makeHospital("3333333", 2), 75),
      currentCritical,
      forecastCritical,
    ]);
    expect(alerts).toHaveLength(2);
    expect(alerts.map((alert) => alert.alertReason)).toContain("current_critical");
    expect(alerts.map((alert) => alert.alertReason)).toContain("forecast_critical");
  });

  it("suggests at most three nearest hospitals in the same region and bed type", () => {
    const origin = makeOccupancy(makeHospital("1000001", 0), 90);
    const candidates = [
      makeOccupancy(makeHospital("1000002", 0.1), 40),
      makeOccupancy(makeHospital("1000003", 0.2), 40),
      makeOccupancy(makeHospital("1000004", 0.3), 40),
      makeOccupancy(makeHospital("1000005", 0.4), 40),
      makeOccupancy(makeHospital("1000006", 0.01, 100, "R2"), 40),
      makeOccupancy(makeHospital("1000007", 0.02), 40, "adult_icu"),
    ];
    const suggestions = suggestHospitalDestinations({ alert: origin, candidates, incomingBeds: 10, limit: 5 });
    expect(suggestions).toHaveLength(3);
    expect(suggestions[0].hospital.cnesCode).toBe("1000002");
    expect(suggestions.every((item) => item.occupancyPercentAfter < 85)).toBe(true);
  });

  it("rejects a destination that reaches 85% or is not Normal before receiving patients", () => {
    const origin = makeOccupancy(makeHospital("2000001", 0), 90);
    const reaches85 = makeOccupancy(makeHospital("2000002", 0.1), 75);
    const alreadyAttention = makeOccupancy(makeHospital("2000003", 0.2), 75);
    const accepted = suggestHospitalDestinations({
      alert: origin,
      candidates: [reaches85, alreadyAttention],
      incomingBeds: 10,
    });
    expect(accepted).toHaveLength(0);
  });

  it("rejects transfers larger than the occupied beds at the source", () => {
    const origin = makeOccupancy(makeHospital("5000001", 0), 90);
    expect(() => suggestHospitalDestinations({
      alert: origin,
      candidates: [makeOccupancy(makeHospital("5000002", 0.1), 20)],
      incomingBeds: 91,
    })).toThrow(/não pode superar/);
  });

  it("distributes patients across up to three nearest eligible hospitals without reaching 85%", () => {
    const origin = makeOccupancy(makeHospital("6000001", 0), 90);
    const candidates = [
      makeOccupancy(makeHospital("6000002", 0.1), 70),
      makeOccupancy(makeHospital("6000003", 0.2), 60),
      makeOccupancy(makeHospital("6000004", 0.3), 50),
      makeOccupancy(makeHospital("6000005", 0.4), 20),
    ];
    const result = distributePatientsAcrossHospitals({ alert: origin, candidates, incomingBeds: 30 });
    expect(result.allocations).toHaveLength(2);
    expect(result.allocations.map((item) => item.incomingBeds)).toEqual([14, 16]);
    expect(result.unallocatedBeds).toBe(0);
    expect(result.allocations.every((item) => item.occupancyPercentAfter < 85)).toBe(true);
  });

  it("reports unallocated patients when three eligible hospitals do not have enough residual capacity", () => {
    const origin = makeOccupancy(makeHospital("6100001", 0), 90);
    const candidates = [
      makeOccupancy(makeHospital("6100002", 0.1), 70),
      makeOccupancy(makeHospital("6100003", 0.2), 70),
      makeOccupancy(makeHospital("6100004", 0.3), 70),
    ];
    const result = distributePatientsAcrossHospitals({ alert: origin, candidates, incomingBeds: 50 });
    expect(result.allocations.reduce((sum, item) => sum + item.incomingBeds, 0)).toBe(42);
    expect(result.unallocatedBeds).toBe(8);
  });

  it("caps distribution at three unique destinations and never counts a duplicated CNES twice", () => {
    const origin = makeOccupancy(makeHospital("7100001", 0), 90);
    const first = makeOccupancy(makeHospital("7100002", 0.1), 70);
    const candidates = [
      first,
      { ...first, occupiedBeds: 10 },
      makeOccupancy(makeHospital("7100003", 0.2), 70),
      makeOccupancy(makeHospital("7100004", 0.3), 70),
      makeOccupancy(makeHospital("7100005", 0.4), 70),
    ];
    const result = distributePatientsAcrossHospitals({ alert: origin, candidates, incomingBeds: 60 });
    expect(result.allocations).toHaveLength(3);
    expect(new Set(result.allocations.map((item) => item.hospital.cnesCode)).size).toBe(3);
    expect(result.allocations.reduce((sum, item) => sum + item.incomingBeds, 0)).toBe(42);
    expect(result.unallocatedBeds).toBe(18);
  });

  it("does not distribute from a source at exactly 85% and rejects invalid destination occupancy", () => {
    const boundarySource = makeOccupancy(makeHospital("7200001", 0), 85);
    expect(() => distributePatientsAcrossHospitals({
      alert: boundarySource,
      candidates: [makeOccupancy(makeHospital("7200002", 0.1), 20)],
      incomingBeds: 5,
    })).toThrow(/status Crítico/);

    const criticalSource = makeOccupancy(makeHospital("7200003", 0), 86);
    expect(() => distributePatientsAcrossHospitals({
      alert: criticalSource,
      candidates: [makeOccupancy(makeHospital("7200004", 0.1), 101)],
      incomingBeds: 5,
    })).toThrow(/Leitos ocupados não podem superar/);
  });

  it("reports all patients as unallocated when no destination is eligible", () => {
    const origin = makeOccupancy(makeHospital("7300001", 0), 90);
    const result = distributePatientsAcrossHospitals({ alert: origin, candidates: [], incomingBeds: 25 });
    expect(result.allocations).toHaveLength(0);
    expect(result.unallocatedBeds).toBe(25);
    expect(() => distributePatientsAcrossHospitals({ alert: origin, candidates: [], incomingBeds: 91 }))
      .toThrow(/não pode superar/);
  });

  it("only generates destinations for a critical source hospital", () => {
    const notCritical = makeOccupancy(makeHospital("4000001", 0), 80);
    expect(() => suggestHospitalDestinations({
      alert: notCritical,
      candidates: [makeOccupancy(makeHospital("4000002", 0.1), 20)],
      incomingBeds: 5,
    })).toThrow(/status Crítico/);
  });

  it("uses symmetric straight-line distance", () => {
    const a = makeHospital("3000001", -27.1);
    const b = makeHospital("3000002", -27.2);
    expect(distanceKm(a, b)).toBeCloseTo(distanceKm(b, a), 8);
  });
});
