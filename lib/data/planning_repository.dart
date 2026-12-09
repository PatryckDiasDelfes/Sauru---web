import 'dart:convert';

import 'package:flutter/services.dart';

class PlanningData {
  PlanningData(Map<String, dynamic> source)
      : month = source['month'] as String,
        _distances = _readByOrigin<num>(source['distances'] as Map),
        _flows = _readByOrigin<int>(source['flows'] as Map);

  final String month;
  final Map<String, Map<String, num>> _distances;
  final Map<String, Map<String, int>> _flows;

  Map<String, num> distancesFrom(String origin) =>
      _distances[origin] ?? const {};
  Map<String, int> flowsFrom(String origin) => _flows[origin] ?? const {};

  static Map<String, Map<String, T>> _readByOrigin<T>(Map source) => {
        for (final entry in source.entries)
          entry.key as String: Map<String, T>.unmodifiable(entry.value as Map),
      };
}

final localPlanningData =
    rootBundle.loadString('assets/planejamento_sc.json').then(
          (source) => PlanningData(jsonDecode(source) as Map<String, dynamic>),
        );
