import { describe, expect, it } from "vitest";
import {
  movingAveragePredictor,
  rollingOriginBacktest,
} from "./backtestService";

const weeklySeries = [
  { period: "2026-01-05", value: 10 },
  { period: "2026-01-12", value: 12 },
  { period: "2026-01-19", value: 14 },
  { period: "2026-01-26", value: 16 },
  { period: "2026-02-02", value: 18 },
  { period: "2026-02-09", value: 20 },
];

describe("rollingOriginBacktest", () => {
  it("evaluates only future periods using an expanding history", () => {
    const result = rollingOriginBacktest(weeklySeries, movingAveragePredictor(2), 3);

    expect(result.metrics.sampleCount).toBe(3);
    expect(result.predictions[0]?.period).toBe("2026-01-26");
    expect(result.predictions[0]?.predicted).toBe(12);
    expect(result.metrics.mae).toBeGreaterThan(0);
    expect(result.metrics.wapePercent).not.toBeNull();
  });

  it("rejects insufficient, duplicated and invalid observations", () => {
    expect(() => rollingOriginBacktest(weeklySeries.slice(0, 3), movingAveragePredictor())).toThrow("insuficiente");
    expect(() => rollingOriginBacktest([...weeklySeries, weeklySeries[0]!], movingAveragePredictor())).toThrow("duplicado");
    expect(() => rollingOriginBacktest([{ period: "2026-01-01", value: -1 }, ...weeklySeries], movingAveragePredictor())).toThrow("Valor inválido");
  });

  it("returns null WAPE when all actual values are zero", () => {
    const zeroSeries = weeklySeries.map((point) => ({ ...point, value: 0 }));
    const result = rollingOriginBacktest(zeroSeries, () => 0, 3);

    expect(result.metrics.wapePercent).toBeNull();
    expect(result.metrics.mae).toBe(0);
  });
});
