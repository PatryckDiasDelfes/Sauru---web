export type BedType = "clinical" | "adult_icu";
export type OccupancyStatus = "normal" | "attention" | "critical";

export interface HospitalRegistration {
  cnesCode: string;
  municipalityCodeIbge: string;
  healthRegionCode: string;
  healthRegionName: string;
  name: string;
  latitude: number;
  longitude: number;
  beds: Record<BedType, number>;
}

export interface HospitalOccupancy {
  hospital: HospitalRegistration;
  bedType: BedType;
  occupiedBeds: number;
  observedAt: string;
  /** Optional, externally calculated projection for the same bed type. */
  projectedOccupiedBeds?: number;
  projectionCalculatedAt?: string;
}

export interface ComparableYearPeriod {
  year: number;
  dailyAdmissions: readonly number[];
}

export interface RecentTrendWindow {
  recent28DayAdmissions: number;
  previous28DayAdmissions: number;
}

export interface MunicipalityForecast {
  municipalityCodeIbge: string;
  periodStart: string;
  periodEnd: string;
  expectedAdmissions: number;
  trendFactor: number;
  calculatedAt: string;
  comparableYears: number[];
  methodology: string;
}

export interface ForecastUnavailable {
  available: false;
  reason: string;
}

export interface ForecastAvailable {
  available: true;
  forecast: MunicipalityForecast;
}

export type ForecastOutcome = ForecastAvailable | ForecastUnavailable;

export interface HospitalAlert {
  hospital: HospitalRegistration;
  bedType: BedType;
  currentOccupancyPercent: number;
  projectedOccupancyPercent: number | null;
  status: OccupancyStatus;
  alertReason: "current_critical" | "forecast_critical" | "current_and_forecast_critical";
  observedAt: string;
  projectionCalculatedAt: string | null;
}

export interface DestinationSuggestion {
  hospital: HospitalRegistration;
  bedType: BedType;
  distanceKm: number;
  occupiedBedsAfter: number;
  occupancyPercentAfter: number;
  incomingBeds: number;
}

const CNES_CODE = /^\d{7}$/;
const IBGE_CODE = /^\d{7}$/;
const CRITICAL_THRESHOLD = 85;
const ATTENTION_THRESHOLD = 75;

function assertNonNegativeInteger(value: number, field: string): void {
  if (!Number.isInteger(value) || value < 0) {
    throw new Error(field + " deve ser um inteiro não negativo.");
  }
}

function assertValidDate(value: string, field: string): void {
  if (!value || Number.isNaN(Date.parse(value))) {
    throw new Error(field + " deve ser uma data válida.");
  }
}

function assertIsoDate(value: string, field: string): void {
  const parsed = new Date(value + "T00:00:00.000Z");
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value) ||
      Number.isNaN(parsed.getTime()) || parsed.toISOString().slice(0, 10) !== value) {
    throw new Error(field + " deve usar o formato AAAA-MM-DD.");
  }
}

export function validateHospitalRegistration(hospital: HospitalRegistration): void {
  if (!CNES_CODE.test(hospital.cnesCode)) {
    throw new Error("CNES deve conter exatamente 7 dígitos.");
  }
  if (!IBGE_CODE.test(hospital.municipalityCodeIbge)) {
    throw new Error("Código IBGE do município deve conter exatamente 7 dígitos.");
  }
  if (!hospital.healthRegionCode.trim() || !hospital.healthRegionName.trim()) {
    throw new Error("Hospital deve estar vinculado a uma região de saúde.");
  }
  if (!hospital.name.trim()) {
    throw new Error("Nome do hospital é obrigatório.");
  }
  if (!Number.isFinite(hospital.latitude) || !Number.isFinite(hospital.longitude) ||
      hospital.latitude < -90 || hospital.latitude > 90 ||
      hospital.longitude < -180 || hospital.longitude > 180) {
    throw new Error("Coordenadas geográficas inválidas.");
  }
  assertNonNegativeInteger(hospital.beds.clinical, "Leitos clínicos CNES");
  assertNonNegativeInteger(hospital.beds.adult_icu, "Leitos UTI adulto CNES");
}

export function classifyOccupancy(occupiedBeds: number, totalBeds: number): OccupancyStatus {
  assertNonNegativeInteger(occupiedBeds, "Leitos ocupados");
  assertNonNegativeInteger(totalBeds, "Leitos totais");
  if (totalBeds === 0) throw new Error("Não é possível calcular ocupação sem leitos totais.");
  if (occupiedBeds > totalBeds) {
    throw new Error("Leitos ocupados não podem superar os leitos totais.");
  }
  const rate = (occupiedBeds / totalBeds) * 100;
  if (rate > CRITICAL_THRESHOLD) return "critical";
  if (rate >= ATTENTION_THRESHOLD) return "attention";
  return "normal";
}

export function occupancyPercent(occupiedBeds: number, totalBeds: number): number {
  classifyOccupancy(occupiedBeds, totalBeds);
  return (occupiedBeds / totalBeds) * 100;
}

/**
 * Forecast for the next seven days:
 * mean of each prior year's matching seven-day period, multiplied by
 * the ratio between the latest 28-day daily average and the preceding
 * 28-day daily average. Two comparable prior years are required.
 */
export function forecastMunicipalityNext7Days(input: {
  municipalityCodeIbge: string;
  periodStart: string;
  calculatedAt: string;
  comparableYears: readonly ComparableYearPeriod[];
  recentTrend: RecentTrendWindow;
}): ForecastOutcome {
  if (!IBGE_CODE.test(input.municipalityCodeIbge)) {
    throw new Error("Código IBGE do município deve conter exatamente 7 dígitos.");
  }
  assertIsoDate(input.periodStart, "Início do período previsto");
  assertValidDate(input.calculatedAt, "Data de cálculo");
  if (input.comparableYears.length < 2) {
    return { available: false, reason: "São necessários pelo menos dois anos anteriores comparáveis." };
  }
  const years = new Set<number>();
  const yearlyTotals = input.comparableYears.map((period) => {
    if (years.has(period.year)) throw new Error("Ano histórico duplicado.");
    if (period.year >= Number(input.periodStart.slice(0, 4))) {
      throw new Error("Os períodos comparáveis devem pertencer a anos anteriores à previsão.");
    }
    years.add(period.year);
    if (period.dailyAdmissions.length !== 7) {
      throw new Error("Cada período histórico deve conter exatamente sete dias.");
    }
    period.dailyAdmissions.forEach((value) => assertNonNegativeInteger(value, "Internações históricas"));
    return period.dailyAdmissions.reduce((sum, value) => sum + value, 0);
  });
  assertNonNegativeInteger(input.recentTrend.recent28DayAdmissions, "Internações recentes");
  assertNonNegativeInteger(input.recentTrend.previous28DayAdmissions, "Internações do período anterior");

  const recent = input.recentTrend.recent28DayAdmissions;
  const previous = input.recentTrend.previous28DayAdmissions;
  if (previous === 0 && recent > 0) {
    return { available: false, reason: "A tendência recente não pode ser calculada: o período anterior teve zero internações." };
  }
  const trendFactor = previous === 0 ? 1 : recent / previous;
  const historicalMean = yearlyTotals.reduce((sum, value) => sum + value, 0) / yearlyTotals.length;
  const expectedAdmissions = Math.max(0, Math.round(historicalMean * trendFactor));
  const start = new Date(input.periodStart + "T00:00:00.000Z");
  if (Number.isNaN(start.getTime())) throw new Error("Início do período previsto deve usar AAAA-MM-DD.");
  const end = new Date(start);
  end.setUTCDate(end.getUTCDate() + 6);

  return {
    available: true,
    forecast: {
      municipalityCodeIbge: input.municipalityCodeIbge,
      periodStart: start.toISOString().slice(0, 10),
      periodEnd: end.toISOString().slice(0, 10),
      expectedAdmissions,
      trendFactor,
      calculatedAt: input.calculatedAt,
      comparableYears: [...years].sort((a, b) => a - b),
      methodology: "Média dos totais dos mesmos sete dias nos anos anteriores, ajustada pela razão entre as internações dos últimos 28 dias e dos 28 dias precedentes.",
    },
  };
}

export function buildHospitalAlerts(records: readonly HospitalOccupancy[]): HospitalAlert[] {
  const alerts: HospitalAlert[] = [];
  for (const record of records) {
    validateHospitalRegistration(record.hospital);
    assertValidDate(record.observedAt, "Data de observação da ocupação");
    const totalBeds = record.hospital.beds[record.bedType];
    const currentStatus = classifyOccupancy(record.occupiedBeds, totalBeds);
    const currentRate = occupancyPercent(record.occupiedBeds, totalBeds);
    let projectedRate: number | null = null;
    let projectedCritical = false;

    if (record.projectedOccupiedBeds !== undefined) {
      if (!record.projectionCalculatedAt) {
        throw new Error("Projeção hospitalar exige data de cálculo.");
      }
      assertValidDate(record.projectionCalculatedAt, "Data de cálculo da projeção");
      assertNonNegativeInteger(record.projectedOccupiedBeds, "Leitos projetados");
      // A projeção pode exceder 100% como sinal de demanda acima da capacidade;
      // a ocupação observada continua sujeita ao limite rígido da RN-03.
      projectedRate = (record.projectedOccupiedBeds / totalBeds) * 100;
      projectedCritical = projectedRate > CRITICAL_THRESHOLD;
    }

    const currentCritical = currentStatus === "critical";
    if (!currentCritical && !projectedCritical) continue;
    alerts.push({
      hospital: record.hospital,
      bedType: record.bedType,
      currentOccupancyPercent: currentRate,
      projectedOccupancyPercent: projectedRate,
      status: "critical",
      alertReason: currentCritical && projectedCritical
        ? "current_and_forecast_critical"
        : currentCritical ? "current_critical" : "forecast_critical",
      observedAt: record.observedAt,
      projectionCalculatedAt: record.projectionCalculatedAt ?? null,
    });
  }
  return alerts.sort((a, b) =>
    Math.max(b.currentOccupancyPercent, b.projectedOccupancyPercent ?? 0) -
    Math.max(a.currentOccupancyPercent, a.projectedOccupancyPercent ?? 0),
  );
}

export function distanceKm(
  origin: Pick<HospitalRegistration, "latitude" | "longitude">,
  destination: Pick<HospitalRegistration, "latitude" | "longitude">,
): number {
  const radians = (degrees: number) => degrees * Math.PI / 180;
  const latitudeDelta = radians(destination.latitude - origin.latitude);
  const longitudeDelta = radians(destination.longitude - origin.longitude);
  const originLatitude = radians(origin.latitude);
  const destinationLatitude = radians(destination.latitude);
  const a = Math.sin(latitudeDelta / 2) ** 2 +
    Math.cos(originLatitude) * Math.cos(destinationLatitude) *
    Math.sin(longitudeDelta / 2) ** 2;
  return 6371 * 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
}

export interface DistributionAllocation {
  hospital: HospitalRegistration;
  bedType: BedType;
  distanceKm: number;
  incomingBeds: number;
  occupiedBedsBefore: number;
  occupiedBedsAfter: number;
  occupancyPercentAfter: number;
  maxReceivableBeds: number;
}

/**
 * Distributes patients greedily by nearest eligible hospital.
 * Each destination must be Normal before receiving patients and remain
 * strictly below 85% after allocation. At most three destinations are used.
 */
export function distributePatientsAcrossHospitals(input: {
  alert: HospitalOccupancy;
  candidates: readonly HospitalOccupancy[];
  incomingBeds: number;
  limit?: number;
}): { allocations: DistributionAllocation[]; unallocatedBeds: number } {
  validateHospitalRegistration(input.alert.hospital);
  assertValidDate(input.alert.observedAt, "Data de observação da ocupação de origem");
  const sourceTotal = input.alert.hospital.beds[input.alert.bedType];
  const sourceStatus = classifyOccupancy(input.alert.occupiedBeds, sourceTotal);
  const forecastCritical = input.alert.projectedOccupiedBeds !== undefined &&
    input.alert.projectedOccupiedBeds / sourceTotal * 100 > CRITICAL_THRESHOLD;
  if (input.alert.projectedOccupiedBeds !== undefined) {
    assertNonNegativeInteger(input.alert.projectedOccupiedBeds, "Leitos projetados na origem");
    if (!input.alert.projectionCalculatedAt) throw new Error("Projeção da origem exige data de cálculo.");
    assertValidDate(input.alert.projectionCalculatedAt, "Data de cálculo da projeção de origem");
  }
  if (sourceStatus !== "critical" && !forecastCritical) {
    throw new Error("O hospital de origem precisa estar em status Crítico atual ou previsto.");
  }
  assertNonNegativeInteger(input.incomingBeds, "Quantidade de pacientes a distribuir");
  if (input.incomingBeds > input.alert.occupiedBeds) {
    throw new Error("A quantidade transferida não pode superar os leitos ocupados na origem.");
  }
  if (input.incomingBeds === 0) return { allocations: [], unallocatedBeds: 0 };
  const requestedLimit = input.limit ?? 3;
  if (!Number.isInteger(requestedLimit) || requestedLimit < 1) {
    throw new Error("Limite de destinos deve ser um inteiro positivo.");
  }
  const limit = Math.min(requestedLimit, 3);
  const seenCandidateCnes = new Set<string>();
  const eligible = input.candidates.flatMap((candidate) => {
    // A facility must contribute capacity only once, even if duplicated in the input.
    if (seenCandidateCnes.has(candidate.hospital.cnesCode)) return [];
    seenCandidateCnes.add(candidate.hospital.cnesCode);
    validateHospitalRegistration(candidate.hospital);
    assertValidDate(candidate.observedAt, "Data de observação da ocupação do destino");
    if (candidate.bedType !== input.alert.bedType ||
        candidate.hospital.healthRegionCode !== input.alert.hospital.healthRegionCode ||
        candidate.hospital.cnesCode === input.alert.hospital.cnesCode) return [];
    const total = candidate.hospital.beds[candidate.bedType];
    const status = classifyOccupancy(candidate.occupiedBeds, total);
    if (status !== "normal") return [];
    // Largest integer occupancy that remains strictly below 85%.
    const maxOccupiedAfter = Math.ceil(total * CRITICAL_THRESHOLD / 100) - 1;
    const maxReceivableBeds = Math.max(0, maxOccupiedAfter - candidate.occupiedBeds);
    if (maxReceivableBeds === 0) return [];
    return [{
      hospital: candidate.hospital,
      bedType: candidate.bedType,
      distanceKm: distanceKm(input.alert.hospital, candidate.hospital),
      occupiedBedsBefore: candidate.occupiedBeds,
      maxReceivableBeds,
      totalBeds: total,
    }];
  }).sort((a, b) => a.distanceKm - b.distanceKm).slice(0, limit);

  let remaining = input.incomingBeds;
  const allocations: DistributionAllocation[] = [];
  for (const candidate of eligible) {
    if (remaining === 0) break;
    const incomingBeds = Math.min(remaining, candidate.maxReceivableBeds);
    const occupiedBedsAfter = candidate.occupiedBedsBefore + incomingBeds;
    allocations.push({
      hospital: candidate.hospital,
      bedType: candidate.bedType,
      distanceKm: candidate.distanceKm,
      incomingBeds,
      occupiedBedsBefore: candidate.occupiedBedsBefore,
      occupiedBedsAfter,
      occupancyPercentAfter: occupiedBedsAfter / candidate.totalBeds * 100,
      maxReceivableBeds: candidate.maxReceivableBeds,
    });
    remaining -= incomingBeds;
  }
  return { allocations, unallocatedBeds: remaining };
}

/** Same health region and bed type; current status Normal; projected occupancy strictly below 85%. */
export function suggestHospitalDestinations(input: {
  alert: HospitalOccupancy;
  candidates: readonly HospitalOccupancy[];
  incomingBeds: number;
  limit?: number;
}): DestinationSuggestion[] {
  validateHospitalRegistration(input.alert.hospital);
  assertValidDate(input.alert.observedAt, "Data de observação da ocupação de origem");
  const sourceTotalBeds = input.alert.hospital.beds[input.alert.bedType];
  const sourceStatus = classifyOccupancy(input.alert.occupiedBeds, sourceTotalBeds);
  const sourceForecastCritical = input.alert.projectedOccupiedBeds !== undefined &&
    input.alert.projectedOccupiedBeds / sourceTotalBeds * 100 > CRITICAL_THRESHOLD;
  if (input.alert.projectedOccupiedBeds !== undefined) {
    assertNonNegativeInteger(input.alert.projectedOccupiedBeds, "Leitos projetados na origem");
    if (!input.alert.projectionCalculatedAt) throw new Error("Projeção da origem exige data de cálculo.");
    assertValidDate(input.alert.projectionCalculatedAt, "Data de cálculo da projeção de origem");
  }
  if (sourceStatus !== "critical" && !sourceForecastCritical) {
    throw new Error("O hospital de origem precisa estar em status Crítico atual ou previsto.");
  }
  assertNonNegativeInteger(input.incomingBeds, "Quantidade de pacientes/leitos a receber");
  if (input.incomingBeds > input.alert.occupiedBeds) {
    throw new Error("A quantidade transferida não pode superar os leitos ocupados na origem.");
  }
  if (input.incomingBeds === 0) return [];
  const requestedLimit = input.limit ?? 3;
  if (!Number.isInteger(requestedLimit) || requestedLimit < 1) {
    throw new Error("Limite de destinos deve ser um inteiro positivo.");
  }
  const limit = Math.min(requestedLimit, 3);

  return input.candidates
    .filter((candidate) => {
      if (candidate.hospital.cnesCode === input.alert.hospital.cnesCode) return false;
      validateHospitalRegistration(candidate.hospital);
      if (candidate.hospital.healthRegionCode !== input.alert.hospital.healthRegionCode) return false;
      if (candidate.bedType !== input.alert.bedType) return false;
      const totalBeds = candidate.hospital.beds[candidate.bedType];
      const currentStatus = classifyOccupancy(candidate.occupiedBeds, totalBeds);
      if (currentStatus !== "normal") return false;
      const occupiedAfter = candidate.occupiedBeds + input.incomingBeds;
      if (occupiedAfter > totalBeds) return false;
      return occupancyPercent(occupiedAfter, totalBeds) < CRITICAL_THRESHOLD;
    })
    .map((candidate) => {
      const totalBeds = candidate.hospital.beds[candidate.bedType];
      const occupiedBedsAfter = candidate.occupiedBeds + input.incomingBeds;
      return {
        hospital: candidate.hospital,
        bedType: candidate.bedType,
        distanceKm: distanceKm(input.alert.hospital, candidate.hospital),
        occupiedBedsAfter,
        occupancyPercentAfter: occupancyPercent(occupiedBedsAfter, totalBeds),
        incomingBeds: input.incomingBeds,
      };
    })
    .sort((a, b) => a.distanceKm - b.distanceKm)
    .slice(0, limit);
}
