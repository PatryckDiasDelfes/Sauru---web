import 'package:flutter_test/flutter_test.dart';
import 'package:sauru/application/forecasting/forecast_service.dart';
import 'package:sauru/data.dart';

void main() {
  const service = ForecastService();

  group('ForecastService', () {
    test('retorna a quantidade de semanas solicitada', () {
      final result = service.project(city: cities.first, horizonWeeks: 8);
      expect(result.points, hasLength(8));
    });

    test('projeta demanda não negativa e limites ordenados', () {
      final result = service.project(city: cities.first, horizonWeeks: 12);
      for (final point in result.points) {
        expect(point.lowerBound, greaterThanOrEqualTo(0));
        expect(point.lowerBound, lessThanOrEqualTo(point.expected));
        expect(point.expected, lessThanOrEqualTo(point.upperBound));
      }
    });

    test('rejeita horizonte inválido', () {
      expect(
        () => service.project(city: cities.first, horizonWeeks: 0),
        throwsArgumentError,
      );
    });
  });
}
