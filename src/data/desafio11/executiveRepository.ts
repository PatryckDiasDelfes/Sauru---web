import dataset from "./assets/desafio11.json";
import type { Desafio11City } from "./desafio11Repository";

interface ExecutiveDataset {
  firstMonth: string;
  lastMonth: string;
  cities: Desafio11City[];
}
const data = dataset as ExecutiveDataset;

export function getExecutiveMunicipalities(): readonly Desafio11City[] {
  return data.cities;
}

export function getExecutivePeriod() {
  return { firstMonth: data.firstMonth, lastMonth: data.lastMonth };
}
