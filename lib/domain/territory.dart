class Municipality {
  Municipality(Map<String, dynamic> row)
      : code = row['code'] as String,
        name = row['name'] as String,
        region = row['region'] as String,
        admissions = Map<String, int>.from(row['admissions'] as Map),
        patientDays = row['patientDays'] as int?,
        beds = row['beds'] as int?,
        equipment = row['equipment'] as int?;

  final String code, name, region;
  final Map<String, int> admissions;
  final int? beds, equipment, patientDays;
}

class TerritoryData {
  TerritoryData(Map<String, dynamic> data)
      : firstMonth = data['firstMonth'] as String,
        month = data['lastMonth'] as String,
        cities = (data['cities'] as List)
            .map((row) => Municipality(row as Map<String, dynamic>))
            .toList();

  final String firstMonth, month;
  final List<Municipality> cities;
  List<String> get months =>
      cities.expand((city) => city.admissions.keys).toSet().toList()..sort();

  Municipality city(String code) =>
      cities.firstWhere((city) => city.code == code);

  int total(int? Function(Municipality) value) =>
      cities.fold(0, (sum, city) => sum + (value(city) ?? 0));
}
