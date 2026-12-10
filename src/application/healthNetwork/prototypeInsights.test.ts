import { describe, expect, it } from "vitest";
import { buildDemoAlerts, getDemoHospitalSnapshots, parsePlanningIntent, summarizeAdmissionsByRegion } from "./prototypeInsights";
import type { Desafio11City } from "../../data/desafio11/desafio11Repository";

describe("prototype insights", () => {
  it("creates snapshots with consistent occupancy and capacity", () => {
    const snapshots = getDemoHospitalSnapshots("clinical");
    expect(snapshots).toHaveLength(4);
    expect(snapshots.map((hospital) => hospital.name)).toEqual([
      "Hospital Santa Isabel",
      "Hospital Santo Antônio",
      "Hospital Unimed Blumenau",
      "Hospital Misericórdia",
    ]);
    expect(snapshots[0].occupancyPercent).toBe(90);
    expect(snapshots[0].availableBeds).toBe(10);
    expect(snapshots[0].status).toBe("critical");
  });

  it("builds only attention and critical demo alerts, sorted by severity", () => {
    const alerts = buildDemoAlerts();
    expect(alerts.length).toBeGreaterThan(0);
    expect(alerts.every((alert) => alert.occupancyPercent >= 75)).toBe(true);
    expect(alerts[0].severity).toBe("critical");
    expect(alerts.some((alert) => alert.bedType === "adult_icu")).toBe(true);
  });

  it("summarizes municipal admissions by region without treating missing values as zero records", () => {
    const cities: Desafio11City[] = [
      { code: "4202404", name: "Blumenau", region: "Vale", admissions: { "2026-01": 10, "2026-02": 5 }, beds: null, equipment: null, patientDays: null },
      { code: "4205407", name: "Florianópolis", region: "Litoral", admissions: { "2026-01": 8 }, beds: null, equipment: null, patientDays: null },
      { code: "4204201", name: "Chapecó", region: "Oeste", admissions: {}, beds: null, equipment: null, patientDays: null },
    ];
    const summaries = summarizeAdmissionsByRegion(cities, "2026-02");
    expect(summaries.find((item) => item.region === "Vale")).toMatchObject({ municipalities: 1, municipalitiesWithRecords: 1, totalAdmissions: 15, latestAdmissions: 5 });
    expect(summaries.find((item) => item.region === "Oeste")?.municipalitiesWithRecords).toBe(0);
  });

  it("parses an explicit ICU and 75 percent objective", () => {
    const intent = parsePlanningIntent("Reduzir a ocupação da UTI adulto para até 75%");
    expect(intent.goal).toBe("at_75");
    expect(intent.bedType).toBe("adult_icu");
    expect(intent.confidence).toBe("high");
  });

  it("marks vague natural language as low confidence", () => {
    const intent = parsePlanningIntent("Preciso melhorar a rede");
    expect(intent.confidence).toBe("low");
  });
});
