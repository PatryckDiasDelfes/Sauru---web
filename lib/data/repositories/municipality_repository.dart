import '../../domain/models/city.dart';
import '../demo_data.dart';

abstract interface class MunicipalityRepository {
  Future<List<City>> getAll();
}

/// Repositório temporário de fixtures, substituível por adaptador CSV.
class DemoMunicipalityRepository implements MunicipalityRepository {
  const DemoMunicipalityRepository();

  @override
  Future<List<City>> getAll() async => List.unmodifiable(cities);
}
