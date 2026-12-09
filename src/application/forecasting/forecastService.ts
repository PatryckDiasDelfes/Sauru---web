import type { ForecastHorizonWeeks, Municipality } from "../../domain/models/municipality";

export interface ForecastPoint {
  week: number;
  expected: number;
  lowerBound: number;
  upperBound: number;
}

export interface ForecastResult {
  points: ForecastPoint[];
  currentDemand: number;
  capacity: number;
  peakDemand: number;
  peakWeek: number;
  firstPressureWeek: number | null;
  potentialExcess: number;
  methodology: string;
}

/**
 * Cenário heurístico demonstrativo baseado na tendência mensal do fixture.
 * Não é modelo de machine learning treinado, nem previsão validada.
 */
export function forecastDemand(
  municipality: Municipality,
  horizonWeeks: ForecastHorizonWeeks,
): ForecastResult {
  const weeklyGrowth = Math.pow(1 + municipality.trend / 100, 1 / 4) - 1;
  const points: ForecastPoint[] = [];
  let peakDemand = municipality.demand;
  let peakWeek = 0;
  let firstPressureWeek: number | null =
    municipality.demand > municipality.capacity ? 0 : null;

  for (let week = 1; week <= horizonWeeks; week += 1) {
    const expected = municipality.demand * Math.pow(1 + weeklyGrowth, week);
    const sensitivity = 0.05 + (week / horizonWeeks) * 0.05;
    points.push({
      week,
      expected,
      lowerBound: Math.max(0, expected * (1 - sensitivity)),
      upperBound: expected * (1 + sensitivity),
    });
    if (expected > peakDemand) {
      peakDemand = expected;
      peakWeek = week;
    }
    if (firstPressureWeek === null && expected > municipality.capacity) {
      firstPressureWeek = week;
    }
  }

  return {
    points,
    currentDemand: municipality.demand,
    capacity: municipality.capacity,
    peakDemand,
    peakWeek,
    firstPressureWeek,
    potentialExcess: Math.max(0, peakDemand - municipality.capacity),
    methodology:
      "Tendência mensal composta do fixture; faixa de sensibilidade ilustrativa de 5% a 10%.",
  };
}
