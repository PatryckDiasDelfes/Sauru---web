import 'dart:convert';

import 'package:flutter/services.dart';

import '../domain/territory.dart';

final localTerritoryData = rootBundle.loadString('assets/desafio11.json').then(
      (source) => TerritoryData(jsonDecode(source) as Map<String, dynamic>),
    );

class CatalogSource {
  CatalogSource(Map<String, dynamic> row)
      : file = row['file'] as String,
        columns = (row['columns'] as List).cast<String>(),
        records = row['records'] as int;

  final String file;
  final List<String> columns;
  final int records;
}

final localCatalog =
    rootBundle.loadString('assets/catalogo_desafio11.json').then(
          (source) => (jsonDecode(source) as List)
              .map((row) => CatalogSource(row as Map<String, dynamic>))
              .toList(),
        );

final localMapGeometry = rootBundle.loadString('assets/malha_sc.json').then(
      (source) => jsonDecode(source) as Map<String, dynamic>,
    );
