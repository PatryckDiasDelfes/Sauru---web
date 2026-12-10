import type { IconName } from "../components/Icon";
export type Page = "overview" | "map" | "forecasts" | "cities" | "planning" | "assistant" | "alerts" | "data";
export const nav: { id: Page; label: string; icon: IconName }[] = [
  { id: "overview", label: "Visão geral", icon: "grid" },
  { id: "map", label: "Mapa de saúde", icon: "map" },
  { id: "forecasts", label: "Previsões", icon: "trend" },
  { id: "cities", label: "Municípios", icon: "building" },
  { id: "planning", label: "Planejamento", icon: "route" },
  { id: "assistant", label: "Assistente IA", icon: "activity" },
  { id: "alerts", label: "Central de alertas", icon: "bell" },
  { id: "data", label: "Dados e indicadores", icon: "database" },
];

