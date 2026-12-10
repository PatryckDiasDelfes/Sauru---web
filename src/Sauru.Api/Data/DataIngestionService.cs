using System.Text;
using Dapper;
using Npgsql;

namespace Sauru.Api.Data;

public sealed record IngestionSummary(
    long TotalRecords,
    int TablesLoaded,
    DateTime CompletedAt);

public class DataIngestionService(
    NpgsqlDataSource dataSource,
    IConfiguration configuration,
    ILogger<DataIngestionService> logger)
{
    private const long IngestionLockKey = 8365858285000002L;

    private sealed record DatasetSpec(
        string DatasetName,
        string RelativePath,
        string TableName,
        string Columns,
        string SourceName,
        string DefaultPeriodLabel,
        string? PeriodQuerySql = null);

    private static readonly DatasetSpec[] Datasets =
    [
        new(
            DatasetName: "referencia/grupos_leito.csv",
            RelativePath: Path.Combine("referencia", "grupos_leito.csv"),
            TableName: "bed_group_ref",
            Columns: "bed_group_code, description",
            SourceName: "CNES",
            DefaultPeriodLabel: "Vigente"),
        new(
            DatasetName: "referencia/tipos_leito.csv",
            RelativePath: Path.Combine("referencia", "tipos_leito.csv"),
            TableName: "bed_type_ref",
            Columns: "bed_type_code, description",
            SourceName: "CNES",
            DefaultPeriodLabel: "Vigente"),
        new(
            DatasetName: "referencia/cid10_capitulos.csv",
            RelativePath: Path.Combine("referencia", "cid10_capitulos.csv"),
            TableName: "cid10_chapter_ref",
            Columns: "chapter, description, cid_range",
            SourceName: "DATASUS",
            DefaultPeriodLabel: "CID-10"),
        new(
            DatasetName: "municipios.csv",
            RelativePath: "municipios.csv",
            TableName: "municipality",
            Columns: "ibge6, ibge7, name, health_region_code, health_region_name, macro_region_code, macro_region_name, latitude, longitude, altitude_m, area_km2, is_capital",
            SourceName: "IBGE / DATASUS",
            DefaultPeriodLabel: "2026"),
        new(
            DatasetName: "distancias.csv",
            RelativePath: "distancias.csv",
            TableName: "municipality_distance",
            Columns: "origin_ibge6, destination_ibge6, distance_km",
            SourceName: "IBGE",
            DefaultPeriodLabel: "2026"),
        new(
            DatasetName: "populacao.csv",
            RelativePath: "populacao.csv",
            TableName: "population",
            Columns: "ibge6, ibge7, year, population, source",
            SourceName: "IBGE",
            DefaultPeriodLabel: "2018 — 2026",
            PeriodQuerySql: "SELECT MIN(year)::text || ' — ' || MAX(year)::text FROM sauru.population"),
        new(
            DatasetName: "estabelecimentos.csv",
            RelativePath: "estabelecimentos.csv",
            TableName: "establishment",
            Columns: "cnes, ibge6, trade_name, legal_name, unit_type_code, unit_type, legal_nature_code, legal_nature, management, serves_sus_outpatient, has_hospital_care, has_surgical_center, has_obstetric_center, has_neonatal_center, service_shift, latitude, longitude, active",
            SourceName: "CNES",
            DefaultPeriodLabel: "Vigente"),
        new(
            DatasetName: "leitos_mensal.csv",
            RelativePath: "leitos_mensal.csv",
            TableName: "monthly_bed",
            Columns: "reference_month, cnes, ibge6, bed_group_code, bed_type_code, existing_beds, sus_beds, non_sus_beds",
            SourceName: "CNES",
            DefaultPeriodLabel: "2018-01 — 2026-10",
            PeriodQuerySql: "SELECT MIN(reference_month) || ' — ' || MAX(reference_month) FROM sauru.monthly_bed"),
        new(
            DatasetName: "internacoes_mensal.csv",
            RelativePath: "internacoes_mensal.csv",
            TableName: "monthly_admission",
            Columns: "reference_month, ibge6, cid_chapter, care_character, admissions, icu_admissions, patient_days, icu_days, deaths, total_value",
            SourceName: "SIH/SUS",
            DefaultPeriodLabel: "2018-01 — 2026-09",
            PeriodQuerySql: "SELECT MIN(reference_month) || ' — ' || MAX(reference_month) FROM sauru.monthly_admission"),
        new(
            DatasetName: "fluxo_pacientes.csv",
            RelativePath: "fluxo_pacientes.csv",
            TableName: "patient_flow",
            Columns: "reference_month, residence_ibge6, hospitalization_ibge6, admissions, patient_days, total_value",
            SourceName: "SIH/SUS",
            DefaultPeriodLabel: "2018-01 — 2026-09",
            PeriodQuerySql: "SELECT MIN(reference_month) || ' — ' || MAX(reference_month) FROM sauru.patient_flow"),
        new(
            DatasetName: "srag_semanal.csv",
            RelativePath: "srag_semanal.csv",
            TableName: "srag_weekly",
            Columns: "week_start, residence_ibge6, cases, hospitalized, icu, deaths, covid19, influenza, rsv",
            SourceName: "SIVEP-Gripe",
            DefaultPeriodLabel: "2018-12 — 2026-11",
            PeriodQuerySql: "SELECT TO_CHAR(MIN(week_start), 'YYYY-MM') || ' — ' || TO_CHAR(MAX(week_start), 'YYYY-MM') FROM sauru.srag_weekly")
    ];

    private readonly NpgsqlDataSource _dataSource = dataSource;
    private readonly IConfiguration _configuration = configuration;
    private readonly ILogger<DataIngestionService> _logger = logger;

    public static string LocateDataDirectory(string? configuredPath = null)
    {
        var relativeTarget = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine("DADOS", "dados")
            : configuredPath;

        if (Path.IsPathRooted(relativeTarget))
        {
            if (Directory.Exists(relativeTarget))
                return relativeTarget;

            throw new DirectoryNotFoundException($"Diretório de dados CSV não encontrado: {relativeTarget}");
        }

        foreach (var root in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var current = new DirectoryInfo(root);
            while (current is not null)
            {
                var candidate = Path.Combine(current.FullName, relativeTarget);
                if (Directory.Exists(candidate))
                    return candidate;

                current = current.Parent;
            }
        }

        throw new DirectoryNotFoundException($"Diretório de dados CSV '{relativeTarget}' não encontrado.");
    }

    public async Task<IngestionSummary> IngestDirectoryAsync(
        string dataDirectory,
        bool forceReload = false,
        CancellationToken ct = default)
    {
        var resolvedDir = string.IsNullOrWhiteSpace(dataDirectory)
            ? LocateDataDirectory(_configuration["Sauru:DataDirectory"])
            : LocateDataDirectory(dataDirectory);

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync(
            new CommandDefinition("SELECT pg_advisory_lock(@key)", new { key = IngestionLockKey }, cancellationToken: ct));

        try
        {
            var existingLog = (await conn.QueryAsync<(string DatasetName, long RecordCount, string Status)>(
                new CommandDefinition(
                    "SELECT dataset_name, record_count, status FROM sauru.data_ingestion_log",
                    cancellationToken: ct)))
                .ToDictionary(r => r.DatasetName, r => (r.RecordCount, r.Status), StringComparer.Ordinal);

            long totalRecords = 0;
            var tablesLoaded = 0;

            foreach (var spec in Datasets)
            {
                var csvPath = Path.Combine(resolvedDir, spec.RelativePath);
                if (!File.Exists(csvPath))
                    throw new FileNotFoundException($"Arquivo CSV obrigatório não encontrado: {csvPath}", csvPath);

                if (!forceReload
                    && existingLog.TryGetValue(spec.DatasetName, out var logged)
                    && string.Equals(logged.Status, "Completo", StringComparison.OrdinalIgnoreCase)
                    && logged.RecordCount > 0)
                {
                    var currentCount = await conn.ExecuteScalarAsync<long>(
                        new CommandDefinition($"SELECT COUNT(*)::bigint FROM sauru.{spec.TableName}", cancellationToken: ct));

                    if (currentCount > 0)
                    {
                        _logger.LogInformation(
                            "Dataset {Dataset} já carregado ({Count} registros); mantendo carga existente.",
                            spec.DatasetName,
                            currentCount);
                        totalRecords += currentCount;
                        continue;
                    }
                }

                var count = await CopyCsvIntoTableAsync(conn, spec, csvPath, ct);
                totalRecords += count;
                tablesLoaded++;
            }

            return new IngestionSummary(totalRecords, tablesLoaded, DateTime.UtcNow);
        }
        finally
        {
            await conn.ExecuteAsync(
                new CommandDefinition("SELECT pg_advisory_unlock(@key)", new { key = IngestionLockKey }));
        }
    }

    public async Task<bool> HasLoadedDataAsync(CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var loadedCount = await conn.ExecuteScalarAsync<long>(
            new CommandDefinition(
                "SELECT COALESCE(SUM(record_count), 0)::bigint FROM sauru.data_ingestion_log WHERE status = 'Completo'",
                cancellationToken: ct));
        return loadedCount > 0;
    }

    private async Task<long> CopyCsvIntoTableAsync(
        NpgsqlConnection conn,
        DatasetSpec spec,
        string csvPath,
        CancellationToken ct)
    {
        _logger.LogInformation("Carregando {Dataset} em sauru.{Table}...", spec.DatasetName, spec.TableName);

        await using var tx = await conn.BeginTransactionAsync(ct);

        await conn.ExecuteAsync(
            new CommandDefinition($"TRUNCATE TABLE sauru.{spec.TableName}", transaction: tx, cancellationToken: ct));

        var copySql =
            $"COPY sauru.{spec.TableName} ({spec.Columns}) FROM STDIN (FORMAT csv, HEADER true, NULL '', ENCODING 'UTF8')";

        {
            await using var writer = await conn.BeginTextImportAsync(copySql, ct);
            using var reader = new StreamReader(csvPath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

            var buffer = new char[65_536];
            int charsRead;
            while ((charsRead = await reader.ReadAsync(buffer.AsMemory(0, buffer.Length), ct)) > 0)
            {
                await writer.WriteAsync(buffer.AsMemory(0, charsRead), ct);
            }
        }

        var recordCount = await conn.ExecuteScalarAsync<long>(
            new CommandDefinition($"SELECT COUNT(*)::bigint FROM sauru.{spec.TableName}", transaction: tx, cancellationToken: ct));

        var periodLabel = spec.DefaultPeriodLabel;
        if (!string.IsNullOrWhiteSpace(spec.PeriodQuerySql))
        {
            var computed = await conn.ExecuteScalarAsync<string?>(
                new CommandDefinition(spec.PeriodQuerySql, transaction: tx, cancellationToken: ct));
            if (!string.IsNullOrWhiteSpace(computed))
                periodLabel = computed;
        }

        await conn.ExecuteAsync(
            new CommandDefinition(
                """
                INSERT INTO sauru.data_ingestion_log (dataset_name, source_name, period_label, record_count, status, loaded_at)
                VALUES (@datasetName, @sourceName, @periodLabel, @recordCount, 'Completo', now())
                ON CONFLICT (dataset_name) DO UPDATE
                   SET source_name  = EXCLUDED.source_name,
                       period_label = EXCLUDED.period_label,
                       record_count = EXCLUDED.record_count,
                       status       = EXCLUDED.status,
                       loaded_at    = EXCLUDED.loaded_at
                """,
                new
                {
                    datasetName = spec.DatasetName,
                    sourceName = spec.SourceName,
                    periodLabel,
                    recordCount
                },
                transaction: tx,
                cancellationToken: ct));

        await tx.CommitAsync(ct);

        _logger.LogInformation(
            "Dataset {Dataset} carregado com sucesso: {Count} registros ({Period}).",
            spec.DatasetName,
            recordCount,
            periodLabel);

        return recordCount;
    }
}
