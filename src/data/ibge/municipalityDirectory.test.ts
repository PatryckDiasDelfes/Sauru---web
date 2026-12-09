import { describe, expect, it, vi } from "vitest";
import { fetchSantaCatarinaMunicipalities } from "./municipalityDirectory";

describe("fetchSantaCatarinaMunicipalities", () => {
  it("normalizes and sorts valid Santa Catarina IBGE municipalities", async () => {
    const fetcher = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => [
        { id: 4202404, nome: "Blumenau" },
        { id: 3509502, nome: "Campinas" },
        { id: 4205407, nome: "Florianópolis" },
        { id: 4202404, nome: "Blumenau" },
      ],
    }) as unknown as typeof fetch;

    const result = await fetchSantaCatarinaMunicipalities(fetcher);

    expect(result).toEqual([
      { codeIbge: "4202404", name: "Blumenau" },
      { codeIbge: "4205407", name: "Florianópolis" },
    ]);
  });

  it("fails clearly when the IBGE endpoint is unavailable", async () => {
    const fetcher = vi.fn().mockResolvedValue({
      ok: false,
      status: 503,
    }) as unknown as typeof fetch;

    await expect(fetchSantaCatarinaMunicipalities(fetcher)).rejects.toThrow("HTTP 503");
  });

  it("rejects malformed responses with no valid municipalities", async () => {
    const fetcher = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => [{ id: "4202404", nome: "Blumenau" }],
    }) as unknown as typeof fetch;

    await expect(fetchSantaCatarinaMunicipalities(fetcher)).rejects.toThrow("não retornou municípios válidos");
  });
});
