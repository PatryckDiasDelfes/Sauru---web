import 'package:drift/drift.dart';
import 'package:drift_flutter/drift_flutter.dart';

part 'sauru_database.g.dart';

class Municipalities extends Table {
  TextColumn get ibgeCode => text()();
  TextColumn get name => text()();
  TextColumn get stateCode => text().withDefault(const Constant('SC'))();
  TextColumn get region => text().nullable()();
  RealColumn get latitude => real().nullable()();
  RealColumn get longitude => real().nullable()();
  DateTimeColumn get updatedAt =>
      dateTime().withDefault(currentDateAndTime)();

  @override
  Set<Column> get primaryKey => {ibgeCode};
}

class DatasetImports extends Table {
  IntColumn get id => integer().autoIncrement()();
  TextColumn get sourceName => text()();
  TextColumn get datasetName => text()();
  TextColumn get originalFileName => text()();
  TextColumn get checksum => text()();
  TextColumn get referencePeriod => text().nullable()();
  DateTimeColumn get importedAt =>
      dateTime().withDefault(currentDateAndTime)();
  IntColumn get totalRows => integer().withDefault(const Constant(0))();
  IntColumn get importedRows => integer().withDefault(const Constant(0))();
  IntColumn get rejectedRows => integer().withDefault(const Constant(0))();
  TextColumn get status =>
      text().withDefault(const Constant('processing'))();
  TextColumn get reportJson => text().nullable()();
}

class HealthObservations extends Table {
  IntColumn get id => integer().autoIncrement()();
  TextColumn get municipalityCode =>
      text().references(Municipalities, #ibgeCode)();
  TextColumn get indicatorCode => text()();
  TextColumn get indicatorName => text()();
  RealColumn get value => real()();
  TextColumn get unit => text()();
  TextColumn get referencePeriod => text()();
  TextColumn get status =>
      text().withDefault(const Constant('observed'))();
  TextColumn get sourceName => text()();
  TextColumn get datasetName => text()();
  TextColumn get recordKey => text().unique()();
  RealColumn get completenessRatio => real().nullable()();
  IntColumn get sourceImportId =>
      integer().nullable().references(DatasetImports, #id)();
  DateTimeColumn get importedAt =>
      dateTime().withDefault(currentDateAndTime)();
}

class ResourceCapacitySnapshots extends Table {
  IntColumn get id => integer().autoIncrement()();
  TextColumn get municipalityCode =>
      text().references(Municipalities, #ibgeCode)();
  TextColumn get resourceType => text()();
  TextColumn get resourceName => text().nullable()();
  IntColumn get installedQuantity => integer().nullable()();
  IntColumn get operationalQuantity => integer().nullable()();
  IntColumn get availableQuantity => integer().nullable()();
  DateTimeColumn get referenceDate => dateTime()();
  TextColumn get sourceName => text()();
  TextColumn get datasetName => text()();
  TextColumn get recordKey => text().unique()();
  IntColumn get sourceImportId =>
      integer().nullable().references(DatasetImports, #id)();
  DateTimeColumn get importedAt =>
      dateTime().withDefault(currentDateAndTime)();
}

@DriftDatabase(
  tables: [
    Municipalities,
    DatasetImports,
    HealthObservations,
    ResourceCapacitySnapshots,
  ],
)
class SauruDatabase extends _$SauruDatabase {
  SauruDatabase([QueryExecutor? executor])
      : super(executor ?? _openConnection());

  SauruDatabase.forTesting(DatabaseConnection super.connection);

  @override
  int get schemaVersion => 1;

  @override
  MigrationStrategy get migration => MigrationStrategy(
        beforeOpen: (details) async {
          await customStatement('PRAGMA foreign_keys = ON');
        },
      );

  static DatabaseConnection _openConnection() => driftDatabase(
        name: 'sauru_local',
        web: DriftWebOptions(
          sqlite3Wasm: Uri.parse('sqlite3.wasm'),
          driftWorker: Uri.parse('drift_worker.js'),
        ),
      );
}
