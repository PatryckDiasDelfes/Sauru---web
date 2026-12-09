import 'package:drift/native.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sauru/data/local/csv_observation_importer.dart';
import 'package:sauru/data/local/sauru_database.dart';

void main() {
  late SauruDatabase database;
  late CsvObservationImporter importer;

  const columns = CsvObservationColumns(
    municipalityCode: 'codigo_ibge',
    municipalityName: 'municipio',
    indicatorCode: 'codigo_indicador',
    indicatorName: 'indicador',
    value: 'valor',
    unit: 'unidade',
    referencePeriod: 'periodo',
    status: 'status',
    completenessRatio: 'completude',
  );

  setUp(() {
    database = SauruDatabase.forTesting(DatabaseConnection(NativeDatabase.memory()));
    importer = CsvObservationImporter(database);
  });

  tearDown(() async {
    await database.close();
  });

  test('importa linhas válidas e registra linhas rejeitadas', () async {
    const csv = 'codigo_ibge,municipio,codigo_indicador,indicador,valor,unidade,periodo,status,completude\n'
        '4202404,Blumenau,LEITOS,Leitos ocupados,82,%,2026-11,observed,0.95\n'
        '4202404,Blumenau,LEITOS,Leitos ocupados,inválido,%,2026-12,observed,0.90';

    final result = await importer.import(
      csvContent: csv,
      sourceName: 'Fonte de teste',
      datasetName: 'Indicadores de teste',
      originalFileName: 'teste.csv',
      checksum: 'sha256:teste',
      columns: columns,
    );

    expect(result.totalRows, 2);
    expect(result.importedRows, 1);
    expect(result.rejectedRows, 1);
    expect(result.errors, hasLength(1));

    final observations = await database.select(database.healthObservations).get();
    expect(observations, hasLength(1));
    expect(observations.single.municipalityCode, '4202404');
    expect(observations.single.value, 82);
    expect(observations.single.status, 'observed');

    final imports = await database.select(database.datasetImports).get();
    expect(imports.single.status, 'partial');
    expect(imports.single.rejectedRows, 1);
  });

  test('reimportar o mesmo CSV não duplica observações', () async {
    const csv = 'codigo_ibge,municipio,codigo_indicador,indicador,valor,unidade,periodo,status,completude\n'
        '4202404,Blumenau,LEITOS,Leitos ocupados,82,%,2026-11,observed,0.95';

    Future<CsvImportResult> runImport() => importer.import(
          csvContent: csv,
          sourceName: 'Fonte de teste',
          datasetName: 'Indicadores de teste',
          originalFileName: 'teste.csv',
          checksum: 'sha256:teste',
          columns: columns,
        );

    await runImport();
    await runImport();

    final observations = await database.select(database.healthObservations).get();
    final imports = await database.select(database.datasetImports).get();
    expect(observations, hasLength(1));
    expect(imports, hasLength(2));
  });

  test('recusa arquivo sem cabeçalho obrigatório', () async {
    expect(
      () => importer.import(
        csvContent: 'municipio,valor\nBlumenau,10',
        sourceName: 'Fonte',
        datasetName: 'Dados',
        originalFileName: 'dados.csv',
        checksum: 'sha256:teste',
        columns: columns,
      ),
      throwsFormatException,
    );
  });
}
