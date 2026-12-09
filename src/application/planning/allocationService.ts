import type { Municipality } from "../../domain/models/municipality";

export interface AllocationConstraints {
  respectCapacity: boolean;
  keepSafetyReserve: boolean;
  maxDistanceKm: number;
}

export interface AllocationScenario {
  destination: Municipality;
  distanceKm: number;
  rawSurplus: number;
  availableCapacity: number;
  proposedTransfer: number;
  sourceDemandAfter: number;
  destinationDemandAfter: number;
  sourcePressureAfter: number;
  destinationPressureAfter: number;
  remainingCapacity: number;
  feasible: boolean;
  score: number;
  reasons: string[];
}

export function distanceKm(origin: Municipality, destination: Municipality): number {
  const toRadians = (degrees: number) => (degrees * Math.PI) / 180;
  const latitudeDelta = toRadians(destination.latitude - origin.latitude);
  const longitudeDelta = toRadians(destination.longitude - origin.longitude);
  const originLatitude = toRadians(origin.latitude);
  const destinationLatitude = toRadians(destination.latitude);
  const haversine =
    Math.sin(latitudeDelta / 2) ** 2 +
    Math.cos(originLatitude) *
      Math.cos(destinationLatitude) *
      Math.sin(longitudeDelta / 2) ** 2;
  return 6371 * 2 * Math.atan2(Math.sqrt(haversine), Math.sqrt(1 - haversine));
}

/**
 * Simulação determinística sobre dados fictícios.
 * Não verifica compatibilidade clínica, transporte, regulação ou leitos reais.
 */
export function simulateAllocation(
  origin: Municipality,
  destination: Municipality,
  requestedTransfer: number,
  constraints: AllocationConstraints,
): AllocationScenario {
  const distance = distanceKm(origin, destination);
  const rawSurplus = Math.max(0, destination.capacity - destination.demand);
  const reserve = constraints.keepSafetyReserve
    ? Math.ceil(destination.capacity * 0.2)
    : 0;
  const availableCapacity = constraints.respectCapacity
    ? Math.max(0, rawSurplus - reserve)
    : requestedTransfer;
  const proposedTransfer = Math.min(
    Math.max(0, Math.floor(requestedTransfer)),
    availableCapacity,
  );
  const withinDistance = distance <= constraints.maxDistanceKm;
  const feasible = proposedTransfer > 0 && withinDistance;
  const sourceDemandAfter = Math.max(0, origin.demand - proposedTransfer);
  const destinationDemandAfter = destination.demand + proposedTransfer;
  const sourcePressureAfter = (sourceDemandAfter / Math.max(1, origin.capacity)) * 100;
  const destinationPressureAfter =
    (destinationDemandAfter / Math.max(1, destination.capacity)) * 100;
  const remainingCapacity = Math.max(0, availableCapacity - proposedTransfer);
  const distanceScore = Math.max(
    0,
    1 - distance / Math.max(1, constraints.maxDistanceKm),
  );
  const capacityScore =
    availableCapacity / Math.max(1, destination.capacity);
  const score = (distanceScore * 0.6 + Math.min(1, capacityScore) * 0.4) * 100;

  const reasons = [
    `Distância aproximada: ${distance.toFixed(1)} km.`,
    `Excedente fictício do destino: ${rawSurplus} atendimentos/semana.`,
    ...(constraints.keepSafetyReserve
      ? [`Reserva simulada de 20%: ${reserve} atendimentos/semana.`]
      : []),
    ...(proposedTransfer < requestedTransfer
      ? ["Volume limitado pelo excedente do fixture."]
      : []),
    ...(!withinDistance
      ? [`Distância supera o limite de ${constraints.maxDistanceKm} km.`]
      : []),
    "Compatibilidade clínica, transporte, regulação e disponibilidade real exigem validação externa.",
  ];

  return {
    destination,
    distanceKm: distance,
    rawSurplus,
    availableCapacity,
    proposedTransfer,
    sourceDemandAfter,
    destinationDemandAfter,
    sourcePressureAfter,
    destinationPressureAfter,
    remainingCapacity,
    feasible,
    score,
    reasons,
  };
}

export function rankAllocationAlternatives(
  origin: Municipality,
  candidates: readonly Municipality[],
  requestedTransfer: number,
  constraints: AllocationConstraints,
): AllocationScenario[] {
  return candidates
    .filter((candidate) => candidate.name !== origin.name)
    .map((candidate) =>
      simulateAllocation(origin, candidate, requestedTransfer, constraints),
    )
    .sort((a, b) => {
      if (a.feasible !== b.feasible) return a.feasible ? -1 : 1;
      return b.score - a.score;
    });
}
