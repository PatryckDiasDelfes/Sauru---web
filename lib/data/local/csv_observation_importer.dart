import 'dart:convert';

import 'package:csv/csv.dart';
import 'package:drift/drift.dart';

import 'sauru_database.dart';

/// Mapeia nomes exatos de cabeçalhos do arquivo para o contrato interno.
/// Não pressupõe nomes de colunas de DATASUS ou de qualquer fornecedor.
class CsvObservationColumns {
  const CsvObservationColumns({
    required this.municipalityCode,
    required this.municipalityName,
    required this.indicatorCode,
    required this.indicatorName,
    required this.value,
    required this.unit,
    required this.referencePeriod,
    required this.status,
    this.stateCode,
    this.completenessRatio,
  });

  final String municipalityCode;
  final String municipalityName;
  final String indicatorCode;
  final String indicatorName;
  final String value;
  final String unit;
  final String referencePeriod;
  final String status;
  final String? stateCode;
  final String? completenessRatio;
}

class CsvImportResult {
  const CsvImportResult({
    required this.importId,
    required this.totalRows,
    required this.importedRows,
    required this.rejectedRows,
    required this.errors,
  });

  final int importId;
  final int totalRows;
  final int importedRows;
  final int rejectedRows;
  final List<String> errors;
}

class CsvObservationImporter {
  const CsvObservationImporter(this.database);

  final SauruDatabase database;

  Future<CsvImportResult> import({
    required String csvContent,
    required String sourceName,
    required String datasetName,
    required String originalFileName,
    required String checksum,
    required CsvObservationColumns columns,
    String? referencePeriod,
    String fieldDelimiter = ',',
  }) async {
    final rows = CsvToListConverter(
      fieldDelimiter: fieldDelimiter,
      shouldParseNumbers: false,
    ).convert(csvContent);
    if (rows.isEmpty || rows.first.isEmpty) {
      throw const FormatException('O CSV não contém cabeçalho.');
    }

    final headers = rows.first
        .map((cell) => cell.toString().trim())
        .toList(growable: false);
    headers[0] = headers[0].replaceFirst('\uFEFF', '');
    if (headers.toSet().length != headers.length) {
      throw const FormatException('O CSV contém cabeçalhos duplicados.');
    }

    final indexes = <String, int>{
      for (var index = 0; index < headers.length; index++)
        headers[index]: index,
    };
    final requiredHeaders = [
      columns.municipalityCode,
      columns.municipalityName,
      columns.indicatorCode,
      columns.indicatorName,
      columns.value,
      columns.unit,
      columns.referencePeriod,
      columns.status,
    ];
    for (final header in requiredHeaders) {
      if (!indexes.containsKey(header)) {
        throw FormatException('Cabeçalho obrigatório ausente: $header');
      }
    }
    for (final optionalHeader in [
      columns.stateCode,
      columns.completenessRatio,
    ]) {
      if (optionalHeader != null && !indexes.containsKey(optionalHeader)) {
        throw FormatException('Cabeçalho configurado não encontrado: $optionalHeader');
      }
    }

    final dataRows = rows.skip(1).where(
          (row) => row.any((cell) => cell.toString().trim().isNotEmpty),
        );
    final errors = <String>[];
    var importedRows = 0;
    final normalizedRows = dataRows.toList(growable: false);

    final importId = await database.transaction(() async {
      final batch = await database.into(database.datasetImports).insertReturning(
            DatasetImportsCompanion.insert(
              sourceName: sourceName,
              datasetName: datasetName,
              originalFileName: originalFileName,
              checksum: checksum,
              referencePeriod: Value(referencePeriod),
            ),
          );

      for (var index = 0; index < normalizedRows.length; index++) {
        final row = normalizedRows[index];
        final lineNumber = index + 2;
        try {
          String read(String header) {
            final columnIndex = indexes[header]!;
            if (columnIndex >= row.length) return '';
            return row[columnIndex].toString().trim();
          }

          final municipalityCode = read(columns.municipalityCode);
          final municipalityName = read(columns.municipalityName);
          final indicatorCode = read(columns.indicatorCode);
          final indicatorName = read(columns.indicatorName);
          final rawValue = read(columns.value);
          final unit = read(columns.unit);
          final rowPeriod = read(columns.referencePeriod);
          final status = read(columns.status).toLowerCase();

          if (!RegExp(r'^\d{7}$').hasMatch(municipalityCode)) {
            throw const FormatException('Código IBGE deve conter 7 dígitos.');
          }
          if (municipalityName.isEmpty ||
              indicatorCode.isEmpty ||
              indicatorName.isEmpty ||
              unit.isEmpty ||
              rowPeriod.isEmpty) {
            throw const FormatException('Campo obrigatório vazio.');
          }
          if (!{'observed', 'estimated', 'simulated'}.contains(status)) {
            throw const FormatException(
              'Status deve ser observed, estimated ou simulated.',
            );
          }

          final parsedValue = _parseNumber(rawValue);
          if (parsedValue == null) {
            throw const FormatException('Valor numérico inválido.');
          }

          double? completeness;
          if (columns.completenessRatio != null) {
            final rawCompleteness = read(columns.completenessRatio!);
            if (rawCompleteness.isNotEmpty) {
              completeness = _parseNumber(rawCompleteness);
              if (completeness == null ||
                  completeness < 0 ||
                  completeness > 1) {
                throw const FormatException(
                  'Completude deve ser um número entre 0 e 1.',
                );
              }
            }
          }

          final stateCode = columns.stateCode == null
              ? 'SC'
              : read(columns.stateCode!);
          await database.into(database.municipalities).insertOnConflictUpdate(
                MunicipalitiesCompanion.insert(
                  ibgeCode: municipalityCode,
                  name: municipalityName,
                  stateCode: Value(stateCode.isEmpty ? 'SC' : stateCode),
                ),
              );

          final recordKey = _stableHash([
            sourceName,
            datasetName,
            ...row.map((cell) => cell.toString().trim()),
          ].join('\u001f'));

          await database.into(database.healthObservations).insertOnConflictUpdate(
                HealthObservationsCompanion.insert(
                  municipalityCode: municipalityCode,
                  indicatorCode: indicatorCode,
                  indicatorName: indicatorName,
                  value: parsedValue,
                  unit: unit,
                  referencePeriod: rowPeriod,
                  status: Value(status),
                  sourceName: sourceName,
                  datasetName: datasetName,
                  recordKey: recordKey,
                  completenessRatio: Value(completeness),
                  sourceImportId: Value(batch.id),
                ),
              );
          importedRows++;
        } on FormatException catch (error) {
          errors.add('Linha $lineNumber: ${error.message}');
        }
      }

      final rejectedRows = normalizedRows.length - importedRows;
      final status = importedRows == 0
          ? 'failed'
          : rejectedRows > 0
              ? 'partial'
              : 'completed';
      await (database.update(database.datasetImports)
            ..where((table) => table.id.equals(batch.id)))
          .write(
        DatasetImportsCompanion(
          totalRows: Value(normalizedRows.length),
          importedRows: Value(importedRows),
          rejectedRows: Value(rejectedRows),
          status: Value(status),
          reportJson: Value(jsonEncode(errors)),
        ),
      );
      return batch.id;
    });

    return CsvImportResult(
      importId: importId,
      totalRows: normalizedRows.length,
      importedRows: importedRows,
      rejectedRows: normalizedRows.length - importedRows,
      errors: List.unmodifiable(errors),
    );
  }

  double? _parseNumber(String raw) {
    var normalized = raw.trim().replaceAll(' ', '');
    if (normalized.contains(',') && normalized.contains('.')) {
      normalized = normalized.replaceAll('.', '').replaceAll(',', '.');
    } else {
      normalized = normalized.replaceAll(',', '.');
    }
    return double.tryParse(normalized);
  }

  String _stableHash(String value) {
    var hash = 0x811c9dc5;
    for (final byte in utf8.encode(value)) {
      hash ^= byte;
      hash = (hash * 0x01000193) & 0xffffffff;
    }
    return hash.toRadixString(16).padLeft(8, '0');
  }
}
