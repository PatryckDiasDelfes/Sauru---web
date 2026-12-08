import 'dart:math' as math;
import '../../domain/models/city.dart';

class ForecastPoint {
  const ForecastPoint({required this.week, required this.expected, required this.lowerBound, required this.upperBound});
  final int week;
  final double expected;
  final double lowerBound;
  final double upperBound;
}

class ForecastResult {
  const ForecastResult({
    required this.points, required this.currentDemand, required this.capacity,
    required this.peakDemand, required this.peakWeek, required this.firstPressureWeek,
    required this.methodology,
  });
  final List<ForecastPoint> points;
  final int currentDemand;
  final int capacity;
  final double peakDemand;
  final int peakWeek;
  final int? firstPressureWeek;
  final String methodology;

  double get potentialExcess => math.max(0.0, peakDemand - capacity).toDouble();
  bool get exceedsCapacity => potentialExcess > 0;
}

/// Projeção heurística para demonstrar o fluxo do produto.
/// Não é modelo treinado e não deve ser usada em decisões assistenciais.
class ForecastService {
  const ForecastService();

  ForecastResult project({required City city, required int horizonWeeks}) {
    if (horizonWeeks <= 0) {
      throw ArgumentError.value(horizonWeeks, 'horizonWeeks', 'Deve ser positivo.');
    }
    // O fixture define trend como variação mensal percentual.
    final weeklyGrowth = math.pow(1 + city.trend / 100, 1 / 4).toDouble() - 1;
    final points = <ForecastPoint>[];
    var peakDemand = city.demand.toDouble();
    var peakWeek = 0;
    int? firstPressureWeek;

    for (var week = 1; week <= horizonWeeks; week++) {
      final expected = (city.demand * math.pow(1 + weeklyGrowth, week)).toDouble();
      final uncertainty = 0.05 + (week / horizonWeeks) * 0.05;
      final lower = math.max(0.0, expected * (1 - uncertainty)).toDouble();
      final upper = expected * (1 + uncertainty);
      points.add(ForecastPoint(week: week, expected: expected, lowerBound: lower, upperBound: upper));
      if (expected > peakDemand) {
        peakDemand = expected;
        peakWeek = week;
      }
      if (firstPressureWeek == null && expected > city.capacity) firstPressureWeek = week;
    }

    return ForecastResult(
      points: List.unmodifiable(points),
      currentDemand: city.demand,
      capacity: city.capacity,
      peakDemand: peakDemand,
      peakWeek: peakWeek,
      firstPressureWeek: firstPressureWeek,
      methodology: 'Tendência mensal composta do conjunto demonstrativo; faixa de sensibilidade ilustrativa de 5% a 10%.',
    );
  }
}
