using System.Text;
using Dapper;
using Microsoft.VisualBasic.FileIO;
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
        string? PeriodQuerySql = null);

    private static readonly DatasetSpec[] Datasets =
    [
        new(
            DatasetName: "referencia/grupos_leito.csv",
            RelativePath: Path.Combine("referencia", "grupos_leito.csv"),
            TableName: "bed_group_ref",
            Columns: "bed_group_code, description",
            SourceName: "CNES"),
        new(
            DatasetName: "referencia/tipos_leito.csv",
            RelativePath: Path.Combine("referencia", "tipos_leito.csv"),
            TableName: "bed_type_ref",
            Columns: "bed_type_code, description",
            SourceName: "CNES"),
        new(
            DatasetName: "referencia/cid10_capitulos.csv",
            RelativePath: Path.Combine("referencia", "cid10_capitulos.csv"),
            TableName: "cid10_chapter_ref",
            Columns: "chapter, description, cid_range",
            SourceName: "DATASUS"),
        new(
            DatasetName: "municipios.csv",
            RelativePath: "municipios.csv",
            TableName: "municipality",
            Columns: "ibge6, ibge7, name, health_region_code, health_region_name, macro_region_code, macro_region_name, latitude, longitude, altitude_m, area_km2, is_capital",
            SourceName: "IBGE / DATASUS"),
        new(
            DatasetName: "distancias.csv",
            RelativePath: "distancias.csv",
            TableName: "municipality_distance",
            Columns: "origin_ibge6, destination_ibge6, distance_km",
            SourceName: "IBGE"),
        new(
            DatasetName: "populacao.csv",
            RelativePath: "populacao.csv",
            TableName: "population",
            Columns: "ibge6, ibge7, year, population, source",
            SourceName: "IBGE",
            PeriodQuerySql: "SELECT MIN(year)::text || ' — ' || MAX(year)::text FROM sauru.population"),
        new(
            DatasetName: "estabelecimentos.csv",
            RelativePath: "estabelecimentos.csv",
            TableName: "establishment",
            Columns: "cnes, ibge6, trade_name, legal_name, unit_type_code, unit_type, legal_nature_code, legal_nature, management, serves_sus_outpatient, has_hospital_care, has_surgical_center, has_obstetric_center, has_neonatal_center, service_shift, latitude, longitude, active",
            SourceName: "CNES"),
        new(
            DatasetName: "leitos_mensal.csv",
            RelativePath: "leitos_mensal.csv",
            TableName: "monthly_bed",
            Columns: "reference_month, cnes, ibge6, bed_group_code, bed_type_code, existing_beds, sus_beds, non_sus_beds",
            SourceName: "CNES",
            PeriodQuerySql: "SELECT MIN(reference_month) || ' — ' || MAX(reference_month) FROM sauru.monthly_bed"),
        new(
            DatasetName: "internacoes_mensal.csv",
            RelativePath: "internacoes_mensal.csv",
            TableName: "monthly_admission",
            Columns: "reference_month, ibge6, cid_chapter, care_character, admissions, icu_admissions, patient_days, icu_days, deaths, total_value",
            SourceName: "SIH/SUS",
            PeriodQuerySql: "SELECT MIN(reference_month) || ' — ' || MAX(reference_month) FROM sauru.monthly_admission"),
        new(
            DatasetName: "fluxo_pacientes.csv",
            RelativePath: "fluxo_pacientes.csv",
            TableName: "patient_flow",
            Columns: "reference_month, residence_ibge6, hospitalization_ibge6, admissions, patient_days, total_value",
            SourceName: "SIH/SUS",
            PeriodQuerySql: "SELECT MIN(reference_month) || ' — ' || MAX(reference_month) FROM sauru.patient_flow"),
        new(
            DatasetName: "srag_semanal.csv",
            RelativePath: "srag_semanal.csv",
            TableName: "srag_weekly",
            Columns: "week_start, residence_ibge6, cases, hospitalized, icu, deaths, covid19, influenza, rsv",
            SourceName: "SIVEP-Gripe",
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

        var files = Datasets.Select(spec => (Spec: spec, Path: Path.Combine(resolvedDir, spec.RelativePath))).ToArray();
        var missing = files.Where(file => !File.Exists(file.Path)).Select(file => file.Spec.DatasetName).ToArray();
        if (missing.Length > 0)
            throw new FileNotFoundException($"O kit CSV em '{resolvedDir}' precisa dos arquivos {string.Join(", ", missing)}.");

        foreach (var (spec, csvPath) in files)
            ValidateCsvHeader(spec, csvPath);

        var metadata = await DataLoadManifest.ReadAsync(
            resolvedDir, Datasets.Select(spec => spec.DatasetName).ToHashSet(StringComparer.Ordinal), ct);

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);
        await conn.ExecuteAsync(
            new CommandDefinition(
                "SELECT pg_advisory_xact_lock(@key)", new { key = IngestionLockKey }, transaction: tx, cancellationToken: ct));

        var existingLog = (await conn.QueryAsync<(string DatasetName, long RecordCount, string Status)>(
            new CommandDefinition(
                "SELECT dataset_name, record_count, status FROM sauru.data_ingestion_log",
                transaction: tx,
                cancellationToken: ct)))
            .ToDictionary(row => row.DatasetName, row => (row.RecordCount, row.Status), StringComparer.Ordinal);

        long totalRecords = 0;
        var tablesLoaded = 0;

        foreach (var (spec, csvPath) in files)
        {
            if (!forceReload
                && existingLog.TryGetValue(spec.DatasetName, out var logged)
                && string.Equals(logged.Status, "Completo", StringComparison.OrdinalIgnoreCase)
                && logged.RecordCount > 0)
            {
                var currentCount = await conn.ExecuteScalarAsync<long>(
                    new CommandDefinition(
                        $"SELECT COUNT(*)::bigint FROM sauru.{spec.TableName}", transaction: tx, cancellationToken: ct));

                if (currentCount == logged.RecordCount)
                {
                    _logger.LogInformation(
                        "Conjunto {Dataset} já carregado com {Count} registros.",
                        spec.DatasetName,
                        currentCount);
                    totalRecords += currentCount;
                    continue;
                }
            }

            var count = await CopyCsvIntoTableAsync(conn, tx, spec, csvPath, metadata.GetValueOrDefault(spec.DatasetName), ct);
            totalRecords += count;
            tablesLoaded++;
        }

        await tx.CommitAsync(ct);
        return new IngestionSummary(totalRecords, tablesLoaded, DateTime.UtcNow);
    }

    public async Task<bool> HasLoadedDataAsync(CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var completedDatasets = await conn.ExecuteScalarAsync<long>(
            new CommandDefinition(
                """
                SELECT COUNT(*)
                  FROM sauru.data_ingestion_log
                 WHERE status = 'Completo' AND dataset_name = ANY(@datasetNames)
                """,
                new { datasetNames = Datasets.Select(dataset => dataset.DatasetName).ToArray() },
                cancellationToken: ct));
        return completedDatasets == Datasets.Length;
    }

    private static void ValidateCsvHeader(DatasetSpec spec, string csvPath)
    {
        using var parser = new TextFieldParser(csvPath, Encoding.UTF8);
        parser.SetDelimiters(",");
        var columns = spec.Columns.Split(", ", StringSplitOptions.None);
        string[]? header;
        try
        {
            header = parser.ReadFields();
        }
        catch (MalformedLineException ex)
        {
            throw new InvalidDataException($"O cabeçalho de '{spec.DatasetName}' é inválido.", ex);
        }

        if (header is null || header.Length != columns.Length || header.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException($"O cabeçalho de '{spec.DatasetName}' deve conter {columns.Length} colunas preenchidas.");

        var headerNames = header.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (headerNames.SetEquals(columns) && !header.SequenceEqual(columns, StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException($"A ordem das colunas de '{spec.DatasetName}' deve seguir {spec.Columns}.");
    }

    private async Task<long> CopyCsvIntoTableAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction tx,
        DatasetSpec spec,
        string csvPath,
        DatasetMetadata? metadata,
        CancellationToken ct)
    {
        _logger.LogInformation("Carregando {Dataset} em sauru.{Table}...", spec.DatasetName, spec.TableName);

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

        if (metadata?.ExpectedRecords is long expected && recordCount != expected)
            throw new InvalidDataException($"O arquivo '{spec.DatasetName}' contém {recordCount} registros e o manifesto informa {expected}.");

        var periodLabel = recordCount == 0 ? "Sem registros" : metadata?.Period ?? "Não informado";
        if (recordCount > 0 && spec.PeriodQuerySql is not null)
        {
            var computed = await conn.ExecuteScalarAsync<string?>(
                new CommandDefinition(spec.PeriodQuerySql, transaction: tx, cancellationToken: ct));
            if (!string.IsNullOrWhiteSpace(computed))
                periodLabel = computed;
        }

        await conn.ExecuteAsync(
            new CommandDefinition(
                """
                INSERT INTO sauru.data_ingestion_log (
                    dataset_name, source_name, period_label, record_count, status, loaded_at,
                    load_kind, source_reference, expected_record_count)
                VALUES (
                    @datasetName, @sourceName, @periodLabel, @recordCount, 'Completo', now(),
                    @loadKind, @sourceReference, @expectedRecordCount)
                ON CONFLICT (dataset_name) DO UPDATE
                   SET source_name           = EXCLUDED.source_name,
                       period_label          = EXCLUDED.period_label,
                       record_count          = EXCLUDED.record_count,
                       status                = EXCLUDED.status,
                       loaded_at             = EXCLUDED.loaded_at,
                       load_kind             = EXCLUDED.load_kind,
                       source_reference      = EXCLUDED.source_reference,
                       expected_record_count = EXCLUDED.expected_record_count
                """,
                new
                {
                    datasetName = spec.DatasetName,
                    sourceName = spec.SourceName,
                    periodLabel,
                    recordCount,
                    loadKind = metadata?.Kind ?? DataLoadManifest.Undocumented,
                    sourceReference = metadata?.Source,
                    expectedRecordCount = metadata?.ExpectedRecords
                },
                transaction: tx,
                cancellationToken: ct));

        _logger.LogInformation(
            "Conjunto {Dataset} validado com {Count} registros ({Period}).",
            spec.DatasetName,
            recordCount,
            periodLabel);

        return recordCount;
    }
}
