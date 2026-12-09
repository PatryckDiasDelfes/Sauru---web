import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import 'data.dart';

String metricValue(int? number) => number == null ? '—' : fmtInt(number);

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
    : month = data['lastMonth'] as String,
      cities = (data['cities'] as List)
          .map((row) => Municipality(row as Map<String, dynamic>))
          .toList();

  static final local = rootBundle.loadString('assets/desafio11.json').then(
    (source) => TerritoryData(jsonDecode(source) as Map<String, dynamic>),
  );

  final String month;
  final List<Municipality> cities;
  List<String> get months =>
      cities.expand((city) => city.admissions.keys).toSet().toList()..sort();

  Municipality city(String code) =>
      cities.firstWhere((city) => city.code == code);

  int total(int? Function(Municipality) value) =>
      cities.fold(0, (sum, city) => sum + (value(city) ?? 0));
}

class LocalTerritory extends StatelessWidget {
  const LocalTerritory({super.key, required this.builder});

  final Widget Function(TerritoryData) builder;

  @override
  Widget build(BuildContext context) => FutureBuilder(
    future: TerritoryData.local,
    builder: (context, snapshot) {
      if (snapshot.hasError) {
        return const Text('Não foi possível carregar a base territorial.');
      }
      final data = snapshot.data;
      return data == null
          ? const Center(child: CircularProgressIndicator())
          : builder(data);
    },
  );
}

class MunicipalityPicker extends StatelessWidget {
  const MunicipalityPicker({
    super.key,
    required this.data,
    required this.selected,
    required this.onChanged,
  });

  final TerritoryData data;
  final String selected;
  final ValueChanged<String> onChanged;

  @override
  Widget build(BuildContext context) => DropdownButton<String>(
    isExpanded: true,
    value: selected,
    items: [
      for (final city in data.cities)
        DropdownMenuItem(value: city.code, child: Text(city.name)),
    ],
    onChanged: (value) {
      if (value != null) onChanged(value);
    },
  );
}
