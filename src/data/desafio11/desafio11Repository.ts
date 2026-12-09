import dataset from "./assets/desafio11.json";
import boundaries from "./assets/malha_sc.json";
import planning from "./assets/planejamento_sc.json";
import catalog from "./assets/catalogo_desafio11.json";

export interface Desafio11City {
  code: string;
  name: string;
  region: string;
  admissions: Record<string, number>;
  beds: number | null;
  equipment: number | null;
  patientDays: number | null;
}
export interface Desafio11Source {
  file: string;
  records: number;
  columns: string[];
  crc32: string;
}
export interface MunicipalityGeometry {
  type: "Polygon" | "MultiPolygon";
  coordinates: number[][][] | number[][][][];
}
interface PlanningData {
  month: string;
  distances: Record<string, Record<string, number>>;
  flows: Record<string, Record<string, number>>;
}
interface Dataset {
  firstMonth: string;
  lastMonth: string;
  cities: Desafio11City[];
}
const data = dataset as Dataset;
const geometryByCode = boundaries as Record<string, MunicipalityGeometry>;
const planningData = planning as PlanningData;
const sourceCatalog = catalog as Desafio11Source[];

const cityByCode = new Map(data.cities.map((city) => [city.code, city]));

export function getDesafio11Municipalities(): readonly Desafio11City[] {
  return data.cities;
}
export function getDesafio11Municipality(code: string): Desafio11City | undefined {
  return cityByCode.get(code);
}
export function getMunicipalityGeometry(code: string): MunicipalityGeometry | undefined {
  return geometryByCode[code];
}
export function getDesafio11SourceCatalog(): readonly Desafio11Source[] {
  return sourceCatalog;
}
export function getDesafio11Period() {
  return { firstMonth: data.firstMonth, lastMonth: data.lastMonth, planningMonth: planningData.month };
}
export function getDesafio11Coverage() {
  return {
    municipalities: data.cities.length,
    municipalitiesWithAdmissions: data.cities.filter((city) => Object.keys(city.admissions).length > 0).length,
    municipalitiesWithBeds: data.cities.filter((city) => city.beds !== null).length,
    municipalitiesWithEquipment: data.cities.filter((city) => city.equipment !== null).length,
    municipalitiesWithPatientDays: data.cities.filter((city) => city.patientDays !== null).length,
    sources: sourceCatalog.length,
    sourceRecords: sourceCatalog.reduce((total, source) => total + source.records, 0),
  };
}
export function getAdmissionsSeries(code: string) {
  const city = cityByCode.get(code);
  if (!city) return [];
  const months = monthRange(data.firstMonth, data.lastMonth);
  return months.map((month) => ({
    month,
    value: Object.prototype.hasOwnProperty.call(city.admissions, month) ? city.admissions[month] : null,
  }));
}
export function getDistanceKm(originCode: string, destinationCode: string): number | null {
  return planningData.distances[originCode]?.[destinationCode] ?? null;
}
export function getHistoricalPatientFlows(originCode: string) {
  return planningData.flows[originCode] ?? {};
}
export function getPlanningReferenceMonth() {
  return planningData.month;
}
function monthRange(first: string, last: string): string[] {
  const result: string[] = [];
  const [startYear, startMonth] = first.split("-").map(Number);
  const [endYear, endMonth] = last.split("-").map(Number);
  let year = startYear;
  let month = startMonth;
  while (year < endYear || (year === endYear && month <= endMonth)) {
    result.push(`${year}-${String(month).padStart(2, "0")}`);
    month += 1;
    if (month === 13) { month = 1; year += 1; }
  }
  return result;
}
