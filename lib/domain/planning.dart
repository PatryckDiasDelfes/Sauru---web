import 'dart:math' as math;

import 'territory.dart';

class PlanningDestination {
  const PlanningDestination(this.name, this.distance, this.limit, this.flow);

  final String name;
  final num distance;
  final int limit;
  final int? flow;
}

List<PlanningDestination> estimateDestinations({
  required Municipality origin,
  required List<Municipality> cities,
  required String referenceMonth,
  required Map<String, num> distances,
  required Map<String, int> flows,
}) {
  final admissions = origin.admissions[referenceMonth] ?? 0;
  final patientDays = origin.patientDays ?? 0;
  if (admissions <= 0 || patientDays <= 0) return [];

  final month = DateTime.parse('$referenceMonth-01');
  final daysInMonth = DateTime(month.year, month.month + 1, 0).day;
  final targets = <PlanningDestination>[];
  for (final city in cities) {
    final distance = distances[city.code];
    final beds = city.beds;
    final used = city.patientDays;
    if (city.code == origin.code ||
        distance == null ||
        beds == null ||
        used == null) {
      continue;
    }

    final free = math.max(0, beds * daysInMonth - used);
    final limit = math.min(admissions, free * admissions ~/ patientDays);
    if (limit > 0) {
      targets.add(
        PlanningDestination(city.name, distance, limit, flows[city.code]),
      );
    }
  }

  targets.sort((a, b) {
    final comparison = a.distance.compareTo(b.distance);
    return comparison != 0 ? comparison : a.name.compareTo(b.name);
  });
  return targets;
}
