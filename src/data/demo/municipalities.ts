import type { Municipality } from "../../domain/models/municipality";

/**
 * Fixture ilustrativa, não é uma extração oficial do SUS.
 * Demanda/capacidade estão expressas como atendimentos por semana.
 * Coordenadas são aproximadas e servem somente à demonstração de distância.
 */
export const demoMunicipalities: readonly Municipality[] = [
  { name: "Lages", region: "Serra", pressure: 91, demand: 284, capacity: 350, trend: 18, risk: "Crítico", color: "#FF5F00", beds: 210, occupancy: 94, professionals: 1260, equipment: 87, latitude: -27.815, longitude: -50.326 },
  { name: "Chapecó", region: "Oeste", pressure: 78, demand: 312, capacity: 400, trend: 11, risk: "Alto", color: "#E8982F", beds: 276, occupancy: 86, professionals: 1498, equipment: 112, latitude: -27.100, longitude: -52.615 },
  { name: "Joinville", region: "Norte", pressure: 72, demand: 510, capacity: 620, trend: 8, risk: "Alto", color: "#E8982F", beds: 468, occupancy: 83, professionals: 2841, equipment: 194, latitude: -26.304, longitude: -48.848 },
  { name: "Blumenau", region: "Vale", pressure: 64, demand: 340, capacity: 420, trend: 4, risk: "Atenção", color: "#D7B968", beds: 329, occupancy: 78, professionals: 1832, equipment: 136, latitude: -26.919, longitude: -49.066 },
  { name: "Florianópolis", region: "Grande Florianópolis", pressure: 48, demand: 386, capacity: 560, trend: -3, risk: "Estável", color: "#527562", beds: 438, occupancy: 71, professionals: 3204, equipment: 228, latitude: -27.595, longitude: -48.548 },
  { name: "Criciúma", region: "Sul", pressure: 57, demand: 236, capacity: 320, trend: 2, risk: "Atenção", color: "#8EA396", beds: 248, occupancy: 76, professionals: 1344, equipment: 105, latitude: -28.677, longitude: -49.369 },
];

export function getMunicipalityByName(name: string): Municipality {
  const municipality = demoMunicipalities.find((item) => item.name === name);
  if (!municipality) throw new Error(`Município demonstrativo não encontrado: ${name}`);
  return municipality;
}
