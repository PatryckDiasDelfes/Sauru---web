import 'package:flutter_test/flutter_test.dart';
import 'package:sauru/application/planning/allocation_service.dart';
import 'package:sauru/data.dart';

void main() {
  const service = AllocationService();

  group('AllocationService', () {
    test('ordena cenários viáveis antes dos inviáveis', () {
      final results = service.rankDestinations(
        origin: cityByName('Blumenau'),
        candidates: cities,
        requestedTransfer: 20,
        constraints: const AllocationConstraints(maxDistanceKm: 250),
      );
      final firstInfeasible = results.indexWhere((item) => !item.feasible);
      if (firstInfeasible >= 0) {
        expect(results.skip(firstInfeasible).every((item) => !item.feasible), isTrue);
      }
    });

    test('não transfere mais que o volume solicitado', () {
      final results = service.rankDestinations(
        origin: cityByName('Blumenau'),
        candidates: cities,
        requestedTransfer: 10,
        constraints: const AllocationConstraints(),
      );
      for (final result in results) {
        expect(result.proposedTransfer, lessThanOrEqualTo(10));
      }
    });

    test('distância é simétrica e positiva', () {
      final a = cityByName('Blumenau');
      final b = cityByName('Florianópolis');
      expect(service.distanceKm(a, b), greaterThan(0));
      expect(service.distanceKm(a, b), closeTo(service.distanceKm(b, a), 0.001));
    });
  });
}
