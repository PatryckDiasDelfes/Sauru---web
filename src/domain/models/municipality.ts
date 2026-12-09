export type RiskLevel = "Crítico" | "Alto" | "Atenção" | "Estável";

export interface Municipality {
  name: string;
  region: string;
  pressure: number;
  demand: number;
  capacity: number;
  trend: number;
  risk: RiskLevel;
  color: string;
  beds: number;
  occupancy: number;
  professionals: number;
  equipment: number;
  latitude: number;
  longitude: number;
}

export type ForecastHorizonWeeks = 8 | 12 | 24;
