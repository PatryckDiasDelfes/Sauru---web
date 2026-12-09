import { describe, expect, it } from "vitest";
import { importObservationsCsv } from "./csvImportService";

describe("importObservationsCsv", () => {
  it("normalizes a semicolon CSV with Brazilian decimal values", () => {
    const csv = "codigo_ibge;indicador;valor;unidade;competencia\n4202404;Casos prováveis;1.234,5;casos;2026-12";
    const result = importObservationsCsv(csv, "dengue.csv", "2026-12-09T12:00:00.000Z");

    expect(result.observations).toHaveLength(1);
    expect(result.observations[0]?.municipalityCodeIbge).toBe("4202404");
    expect(result.observations[0]?.value).toBe(1234.5);
    expect(result.observations[0]?.provenance.referencePeriod).toBe("2026-12");
    expect(result.issues).toHaveLength(0);
  });

  it("parses Brazilian thousands separators without decimal commas", () => {
    const csv = "codigo_ibge,indicador,valor,competencia\n4202404,Casos,1.234,2026-12";
    const result = importObservationsCsv(csv, "thousands.csv");

    expect(result.observations[0]?.value).toBe(1234);
  });

  it("rejects rows with invalid IBGE codes and negative values", () => {
    const csv = "codigo_ibge,indicador,valor,competencia\n123,Casos,2,2026-12\n4202404,Casos,-1,2026-12";
    const result = importObservationsCsv(csv, "invalid.csv");

    expect(result.observations).toHaveLength(0);
    expect(result.issues).toHaveLength(2);
  });

  it("rejects empty values instead of interpreting them as zero", () => {
    const csv = "codigo_ibge,indicador,valor,competencia\n4202404,Casos,,2026-12";
    const result = importObservationsCsv(csv, "empty.csv");

    expect(result.observations).toHaveLength(0);
    expect(result.issues[0]?.reason).toContain("numérico");
  });

  it("rejects duplicate municipality-indicator-period records", () => {
    const csv = "codigo_ibge,indicador,valor,competencia\n4202404,Casos,2,2026-12\n4202404,Casos,3,2026-12";
    const result = importObservationsCsv(csv, "duplicate.csv");

    expect(result.observations).toHaveLength(1);
    expect(result.issues[0]?.reason).toContain("duplicado");
  });

  it("reports missing required columns instead of guessing", () => {
    const result = importObservationsCsv("municipio,casos\nBlumenau,10", "unknown.csv");

    expect(result.observations).toHaveLength(0);
    expect(result.issues[0]?.reason).toContain("código IBGE");
  });

  it("supports quoted delimiters and escaped quotes", () => {
    const csv = 'codigo_ibge,indicador,valor,competencia\n4202404,"Casos, ""prováveis""",10,2026-12';
    const result = importObservationsCsv(csv, "quoted.csv");

    expect(result.observations[0]?.indicatorName).toBe('Casos, "prováveis"');
  });
});
