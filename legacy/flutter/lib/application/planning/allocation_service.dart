import 'dart:math' as math;
import '../../domain/models/city.dart';

class AllocationConstraints {
  const AllocationConstraints({this.respectCapacity = true, this.keepSafetyReserve = true, this.maxDistanceKm = 180});
  final bool respectCapacity;
  final bool keepSafetyReserve;
  final double maxDistanceKm;
}

class AllocationScenario {
  const AllocationScenario({
    required this.destination, required this.distanceKm, required this.availableCapacity,
    required this.proposedTransfer, required this.sourceDemandAfter, required this.destinationDemandAfter,
    required this.feasible, required this.score, required this.reasons,
  });
  final City destination;
  final double distanceKm;
  final int availableCapacity;
  final int proposedTransfer;
  final int sourceDemandAfter;
  final int destinationDemandAfter;
  final bool feasible;
  final double score;
  final List<String> reasons;
}

/// Simulador determinístico sobre fixtures. Não confirma disponibilidade real,
/// compatibilidade clínica, transporte ou autorização regulatória.
class AllocationService {
  const AllocationService();

  List<AllocationScenario> rankDestinations({
    required City origin,
    required Iterable<City> candidates,
    required int requestedTransfer,
    required AllocationConstraints constraints,
  }) {
    if (requestedTransfer < 0) throw ArgumentError.value(requestedTransfer, 'requestedTransfer');
    final scenarios = candidates.where((city) => city.name != origin.name).map((destination) => _evaluate(
      origin: origin, destination: destination, requestedTransfer: requestedTransfer, constraints: constraints,
    )).toList();
    scenarios.sort((a, b) {
      if (a.feasible != b.feasible) return a.feasible ? -1 : 1;
      return b.score.compareTo(a.score);
    });
    return List.unmodifiable(scenarios);
  }

  AllocationScenario _evaluate({
    required City origin,
    required City destination,
    required int requestedTransfer,
    required AllocationConstraints constraints,
  }) {
    final distance = distanceKm(origin, destination);
    final rawSurplus = math.max(0, destination.capacity - destination.demand).toInt();
    final reserve = constraints.keepSafetyReserve ? (destination.capacity * 0.20).ceil() : 0;
    final available = constraints.respectCapacity ? math.max(0, rawSurplus - reserve).toInt() : requestedTransfer;
    final transfer = math.min(requestedTransfer, available).toInt();
    final distanceAllowed = distance <= constraints.maxDistanceKm;
    final feasible = transfer > 0 && distanceAllowed;
    final reasons = <String>[
      'Distância geográfica aproximada: ${distance.toStringAsFixed(1)} km.',
      'Excedente demonstrativo no destino: $rawSurplus atendimentos/semana.',
      if (constraints.keepSafetyReserve) 'Reserva operacional simulada de $reserve atendimentos/semana.',
      if (!distanceAllowed) 'Distância acima do limite definido (${constraints.maxDistanceKm.toStringAsFixed(0)} km).',
      if (transfer < requestedTransfer) 'Volume limitado pela capacidade estimada no fixture.',
      'Compatibilidade clínica, transporte, regulação e disponibilidade real exigem validação externa.',
    ];
    final distanceScore = (1 - (distance / math.max(1, constraints.maxDistanceKm)).clamp(0, 1)).toDouble();
    final capacityScore = destination.capacity == 0 ? 0.0 : (available / destination.capacity).clamp(0, 1).toDouble();
    final score = (distanceScore * 0.6 + capacityScore * 0.4) * 100;

    return AllocationScenario(
      destination: destination,
      distanceKm: distance,
      availableCapacity: available,
      proposedTransfer: transfer,
      sourceDemandAfter: math.max(0, origin.demand - transfer).toInt(),
      destinationDemandAfter: destination.demand + transfer,
      feasible: feasible,
      score: score,
      reasons: List.unmodifiable(reasons),
    );
  }

  double distanceKm(City a, City b) {
    if (a.latitude == null || a.longitude == null || b.latitude == null || b.longitude == null) {
      return double.infinity;
    }
    const earthRadiusKm = 6371.0;
    final lat1 = _radians(a.latitude!);
    final lat2 = _radians(b.latitude!);
    final deltaLat = _radians(b.latitude! - a.latitude!);
    final deltaLon = _radians(b.longitude! - a.longitude!);
    final haversine = math.pow(math.sin(deltaLat / 2), 2) +
        math.cos(lat1) * math.cos(lat2) * math.pow(math.sin(deltaLon / 2), 2);
    return earthRadiusKm * 2 * math.atan2(math.sqrt(haversine), math.sqrt(1 - haversine));
  }

  double _radians(double degrees) => degrees * math.pi / 180;
}
