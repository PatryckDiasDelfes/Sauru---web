using System.Globalization;
using Dapper;
using Npgsql;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;
using Sauru.Api.Services;

namespace Sauru.Api.Data;

public sealed record MunicipalitySnapshotRow(
    string Ibge6,
    string Ibge7,
    string Name,
    string HealthRegionCode,
    string HealthRegionName,
    string MacroRegionCode,
    string MacroRegionName,
    double Latitude,
    double Longitude,
    int Population,
    int TotalBeds,
    int NonIcuTotalBeds,
    int Admissions,
    int PatientDays,
    int IcuDays,
    int ApprovedOutgoingBeds,
    int ApprovedIncomingBeds,
    bool HasAdmissionData)
{
    public BedOccupancyIndicatorDto BuildOccupancyIndicator(string bedType, int daysInMonth)
    {
        var (occupied, adjusted) = HealthRepository.ComputeEffectiveOccupied(
            TotalBeds, NonIcuTotalBeds, PatientDays, IcuDays,
            ApprovedOutgoingBeds, ApprovedIncomingBeds, bedType, daysInMonth);
        return OccupancyCalculator.BuildIndicator(
            bedType, occupied, TotalBeds, simulated: adjusted, hasOccupancyData: HasAdmissionData);
    }
}

public sealed record HospitalBedRow(
    string Ibge6,
    string Cnes,
    string HospitalName,
    int SusBeds);

public sealed record MonthlyAdmissionPointRow(
    string Ibge6,
    string ReferenceMonth,
    int Admissions,
    int PatientDays,
    int IcuDays);

public sealed record MonthlyBedPointRow(
    string ReferenceMonth,
    string Ibge6,
    int TotalBeds,
    int NonIcuTotalBeds);

public sealed record MacroMunicipalityOccupancyRow(
    string Ibge6,
    string MacroRegionCode,
    string MacroRegionName,
    int TotalBeds,
    int NonIcuTotalBeds,
    int PatientDays,
    int IcuDays,
    int ApprovedOutgoingBeds,
    int ApprovedIncomingBeds,
    bool HasAdmissionData);

public sealed record ReceiverRelationRow(
    string DestinationIbge6,
    double? DistanceKm,
    double RecentAvgFlow,
    bool HasFlowHistory);

public sealed record DemandChapterRow(
    string Chapter,
    string Description,
    int Admissions);

public sealed record IngestionLogRow(
    string DatasetName,
    string SourceName,
    string PeriodLabel,
    long RecordCount,
    string Status,
    DateTime LoadedAt,
    string LoadKind,
    string? SourceReference,
    long? ExpectedRecordCount);

public sealed record DecisionInsertParams(
    string HealthRegionCode,
    string ReferenceMonth,
    string BedType,
    string OriginIbge6,
    string DestinationIbge6,
    int BedCount,
    string NormalizedStatus,
    long ManagerUserId,
    string? Note);

public class HealthRepository(NpgsqlDataSource dataSource)
{
    private static readonly Dictionary<string, string> DatasetDescriptions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["municipios.csv"] = "Base territorial e regiões de saúde (CIR)",
        ["distancias.csv"] = "Matriz de distâncias entre sedes municipais",
        ["populacao.csv"] = "População residente municipal",
        ["estabelecimentos.csv"] = "Cadastro de estabelecimentos hospitalares (CNES)",
        ["leitos_mensal.csv"] = "Capacidade mensal de leitos SUS (CNES)",
        ["internacoes_mensal.csv"] = "Internações hospitalares mensais agregadas (SIH/SUS)",
        ["fluxo_pacientes.csv"] = "Fluxo intermunicipal de internações (SIH/SUS)",
        ["srag_semanal.csv"] = "Vigilância semanal de SRAG (SIVEP-Gripe)",
        ["referencia/grupos_leito.csv"] = "Tabela de referência de grupos de leito (CNES)",
        ["referencia/tipos_leito.csv"] = "Tabela de referência de tipos de leito (CNES)",
        ["referencia/cid10_capitulos.csv"] = "Tabela de capítulos CID-10 (DATASUS)"
    };

    private readonly NpgsqlDataSource _dataSource = dataSource;

    private sealed record MonthlyBedDayRow(
        string Ibge6, string ReferenceMonth, int ReferenceBeds, int FamilyBeds,
        long PatientDays, long IcuDays, long NetProjectedBeds);

    private static string GetBedFilterClause(string bedType, string alias = "mb") =>
        bedType == BedTypes.AdultIcu
            ? $"{alias}.bed_type_code = ANY(@icuCodes)"
            : $"{alias}.bed_group_code = '{OccupancyCalculator.ClinicalBedGroupCode}'";

    internal static void EnsureSameHealthRegion(MunicipalitySnapshotRow origin, MunicipalitySnapshotRow destination)
    {
        if (!string.Equals(origin.HealthRegionCode, destination.HealthRegionCode, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Origem e destino devem pertencer à mesma Região de Saúde.");
    }

    public static (int EffectiveOccupied, bool HasApprovedAdjustment) ComputeEffectiveOccupied(
        int totalBeds,
        int nonIcuTotalBeds,
        int patientDays,
        int icuDays,
        int approvedOutgoingBeds,
        int approvedIncomingBeds,
        string bedType,
        int daysInMonth)
    {
        if (totalBeds <= 0)
            return (0, false);

        var safeDays = daysInMonth > 0 ? daysInMonth : 30;
        var familyBeds = bedType == BedTypes.AdultIcu ? totalBeds : nonIcuTotalBeds;
        var bedDays = OccupancyCalculator.EstimateBedDays(bedType, patientDays, icuDays, totalBeds, familyBeds);
        var rawBaseOccupied = (int)Math.Round(bedDays / safeDays, MidpointRounding.AwayFromZero);

        var clampedBase = Math.Clamp(rawBaseOccupied, 0, totalBeds);
        var effectiveOccupied = Math.Clamp(clampedBase - approvedOutgoingBeds + approvedIncomingBeds, 0, totalBeds);
        var hasAdjustment = approvedOutgoingBeds > 0 || approvedIncomingBeds > 0;
        return (effectiveOccupied, hasAdjustment);
    }

    public async Task<HealthStatusDto> CheckHealthAsync(CancellationToken ct = default)
    {
        try
        {
            await using var conn = await _dataSource.OpenConnectionAsync(ct);
            await conn.ExecuteScalarAsync<int>(new CommandDefinition("SELECT 1", cancellationToken: ct));

            var loadedRecords = await conn.ExecuteScalarAsync<long>(
                new CommandDefinition(
                    "SELECT COALESCE(SUM(record_count), 0)::bigint FROM sauru.data_ingestion_log WHERE status = 'Completo'",
                    cancellationToken: ct));

            return new HealthStatusDto(
                Status: "ok",
                Database: "ok",
                DataLoaded: loadedRecords > 0,
                LoadedRecords: loadedRecords,
                CheckedAt: DateTime.UtcNow);
        }
        catch (Exception)
        {
            return new HealthStatusDto(
                Status: "degraded",
                Database: "error",
                DataLoaded: false,
                LoadedRecords: 0,
                CheckedAt: DateTime.UtcNow);
        }
    }

    public async Task<IReadOnlyList<RegionSummaryDto>> GetRegionsAsync(
        string bedType,
        string month,
        CancellationToken ct = default)
    {
        var bedFilter = GetBedFilterClause(bedType);
        var sql = $"""
            SELECT m.health_region_code AS RegionId,
                   m.health_region_name AS Name,
                   MIN(m.macro_region_name) AS MacroRegionName,
                   COUNT(DISTINCT m.ibge6)::int AS TotalMunicipalities,
                   COUNT(DISTINCT hosp.cnes)::int AS TotalHospitalsWithBeds
              FROM sauru.municipality m
              LEFT JOIN (
                    SELECT mb.ibge6, mb.cnes
                      FROM sauru.monthly_bed mb
                     WHERE mb.reference_month = @month
                       AND ({bedFilter})
                     GROUP BY mb.ibge6, mb.cnes
                    HAVING COALESCE(SUM(mb.sus_beds), 0) > 0
                   ) hosp ON hosp.ibge6 = m.ibge6
             GROUP BY m.health_region_code, m.health_region_name
             ORDER BY m.health_region_code
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<RegionSummaryDto>(
            new CommandDefinition(
                sql,
                new { month, icuCodes = OccupancyCalculator.AdultIcuBedTypeCodes },
                cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<IReadOnlyList<string>> GetAvailableMonthsAsync(
        string regionId,
        string bedType,
        CancellationToken ct = default)
    {
        var bedFilter = GetBedFilterClause(bedType);
        var sql = $"""
            SELECT DISTINCT TRIM(b.reference_month) AS reference_month
              FROM (
                    SELECT mb.reference_month, mb.ibge6
                      FROM sauru.monthly_bed mb
                      JOIN sauru.municipality m ON m.ibge6 = mb.ibge6
                     WHERE m.health_region_code = @regionId AND ({bedFilter})
                     GROUP BY mb.reference_month, mb.ibge6
                    HAVING SUM(mb.sus_beds) > 0
                   ) b
             WHERE EXISTS (
                   SELECT 1 FROM sauru.monthly_admission a
                    WHERE a.reference_month = b.reference_month AND a.ibge6 = b.ibge6
                   )
             ORDER BY reference_month DESC
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<string>(new CommandDefinition(
            sql, new { regionId, icuCodes = OccupancyCalculator.AdultIcuBedTypeCodes }, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<RegionSummaryDto?> GetRegionAsync(
        string regionId,
        string bedType,
        string month,
        CancellationToken ct = default)
    {
        var bedFilter = GetBedFilterClause(bedType);
        var sql = $"""
            SELECT m.health_region_code AS RegionId,
                   m.health_region_name AS Name,
                   MIN(m.macro_region_name) AS MacroRegionName,
                   COUNT(DISTINCT m.ibge6)::int AS TotalMunicipalities,
                   COUNT(DISTINCT hosp.cnes)::int AS TotalHospitalsWithBeds
              FROM sauru.municipality m
              LEFT JOIN (
                    SELECT mb.ibge6, mb.cnes
                      FROM sauru.monthly_bed mb
                     WHERE mb.reference_month = @month
                       AND ({bedFilter})
                     GROUP BY mb.ibge6, mb.cnes
                    HAVING COALESCE(SUM(mb.sus_beds), 0) > 0
                   ) hosp ON hosp.ibge6 = m.ibge6
             WHERE m.health_region_code = @regionId
             GROUP BY m.health_region_code, m.health_region_name
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.QueryFirstOrDefaultAsync<RegionSummaryDto>(
            new CommandDefinition(
                sql,
                new { regionId, month, icuCodes = OccupancyCalculator.AdultIcuBedTypeCodes },
                cancellationToken: ct));
    }

    public async Task<IReadOnlyList<MunicipalityLookupDto>> GetMunicipalityCatalogAsync(
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT m.ibge6 AS MunicipalityId,
                   m.name AS Name,
                   m.health_region_code AS HealthRegionId,
                   m.health_region_name AS HealthRegionName,
                   m.macro_region_name AS MacroRegionName
              FROM sauru.municipality m
             ORDER BY m.name
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<MunicipalityLookupDto>(
            new CommandDefinition(sql, cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<IReadOnlyList<MunicipalitySnapshotRow>> GetRegionMunicipalitySnapshotsAsync(
        string regionId,
        string bedType,
        string month,
        CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await QueryMunicipalitySnapshotsAsync(
            conn,
            tx: null,
            whereClause: "m.health_region_code = @regionId",
            extraParam: new { regionId },
            bedType: bedType,
            month: month,
            ct: ct);
    }

    public async Task<MunicipalitySnapshotRow?> GetMunicipalitySnapshotAsync(
        string ibge6,
        string bedType,
        string month,
        CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var list = await QueryMunicipalitySnapshotsAsync(
            conn,
            tx: null,
            whereClause: "m.ibge6 = @ibge6",
            extraParam: new { ibge6 },
            bedType: bedType,
            month: month,
            ct: ct);
        return list.FirstOrDefault();
    }

    private static async Task<IReadOnlyList<MunicipalitySnapshotRow>> QueryMunicipalitySnapshotsAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction? tx,
        string whereClause,
        object extraParam,
        string bedType,
        string month,
        CancellationToken ct)
    {
        var refYear = int.Parse(month[..4], CultureInfo.InvariantCulture);
        var bedFilter = GetBedFilterClause(bedType);

        var sql = $"""
            SELECT TRIM(m.ibge6) AS Ibge6,
                   TRIM(m.ibge7) AS Ibge7,
                   m.name AS Name,
                   m.health_region_code AS HealthRegionCode,
                   m.health_region_name AS HealthRegionName,
                   m.macro_region_code AS MacroRegionCode,
                   m.macro_region_name AS MacroRegionName,
                   m.latitude AS Latitude,
                   m.longitude AS Longitude,
                   COALESCE((
                       SELECT p.population
                         FROM sauru.population p
                        WHERE p.ibge6 = m.ibge6
                        ORDER BY CASE WHEN p.year <= @refYear THEN 0 ELSE 1 END,
                                 ABS(p.year - @refYear) ASC,
                                 p.year DESC
                        LIMIT 1
                   ), 0)::int AS Population,
                   COALESCE(b.total_beds, 0)::int AS TotalBeds,
                   COALESCE(b.non_icu_total_beds, 0)::int AS NonIcuTotalBeds,
                   COALESCE(a.admissions, 0)::int AS Admissions,
                   COALESCE(a.patient_days, 0)::int AS PatientDays,
                   COALESCE(a.icu_days, 0)::int AS IcuDays,
                   COALESCE(dout.outgoing_beds, 0)::int AS ApprovedOutgoingBeds,
                   COALESCE(din.incoming_beds, 0)::int AS ApprovedIncomingBeds,
                   (a.ibge6 IS NOT NULL) AS HasAdmissionData
              FROM sauru.municipality m
              LEFT JOIN (
                    SELECT mb.ibge6,
                           SUM(CASE WHEN ({bedFilter}) THEN mb.sus_beds ELSE 0 END)::int AS total_beds,
                           SUM(CASE WHEN mb.bed_group_code NOT IN ('3', '7') THEN mb.sus_beds ELSE 0 END)::int AS non_icu_total_beds
                      FROM sauru.monthly_bed mb
                     WHERE mb.reference_month = @month
                     GROUP BY mb.ibge6
                   ) b ON b.ibge6 = m.ibge6
              LEFT JOIN (
                    SELECT ma.ibge6,
                           SUM(ma.admissions)::int AS admissions,
                           SUM(ma.patient_days)::int AS patient_days,
                           SUM(ma.icu_days)::int AS icu_days
                      FROM sauru.monthly_admission ma
                     WHERE ma.reference_month = @month
                     GROUP BY ma.ibge6
                   ) a ON a.ibge6 = m.ibge6
              LEFT JOIN (
                    SELECT td.origin_ibge6 AS ibge6,
                           SUM(td.bed_count)::int AS outgoing_beds
                      FROM sauru.transfer_decision td
                     WHERE td.reference_month = @month
                       AND td.bed_type = @bedType
                       AND td.status = 'approved'
                       AND td.forecast_month IS NULL
                     GROUP BY td.origin_ibge6
                   ) dout ON dout.ibge6 = m.ibge6
              LEFT JOIN (
                    SELECT td.destination_ibge6 AS ibge6,
                           SUM(td.bed_count)::int AS incoming_beds
                      FROM sauru.transfer_decision td
                     WHERE td.reference_month = @month
                       AND td.bed_type = @bedType
                       AND td.status = 'approved'
                       AND td.forecast_month IS NULL
                     GROUP BY td.destination_ibge6
                   ) din ON din.ibge6 = m.ibge6
             WHERE {whereClause}
             ORDER BY m.name
            """;

        var parameters = new DynamicParameters(extraParam);
        parameters.Add("month", month);
        parameters.Add("bedType", bedType);
        parameters.Add("refYear", refYear);
        parameters.Add("icuCodes", OccupancyCalculator.AdultIcuBedTypeCodes);

        var rows = await conn.QueryAsync<MunicipalitySnapshotRow>(
            new CommandDefinition(sql, parameters, transaction: tx, cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<IReadOnlyList<HospitalBedRow>> GetHospitalsForMunicipalitiesAsync(
        IReadOnlyCollection<string> ibgeCodes,
        string bedType,
        string month,
        CancellationToken ct = default)
    {
        if (ibgeCodes.Count == 0)
            return [];

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await QueryHospitalsAsync(conn, tx: null, ibgeCodes.ToArray(), bedType, month, ct);
    }

    private static async Task<IReadOnlyList<HospitalBedRow>> QueryHospitalsAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction? tx,
        string[] ibgeCodes,
        string bedType,
        string month,
        CancellationToken ct)
    {
        var bedFilter = GetBedFilterClause(bedType);
        var sql = $"""
            SELECT TRIM(mb.ibge6) AS Ibge6,
                   TRIM(mb.cnes) AS Cnes,
                   COALESCE(
                       NULLIF(TRIM(e.trade_name), ''),
                       NULLIF(TRIM(e.legal_name), ''),
                       'Hospital CNES ' || TRIM(mb.cnes)
                   ) AS HospitalName,
                   COALESCE(SUM(mb.sus_beds), 0)::int AS SusBeds
              FROM sauru.monthly_bed mb
              LEFT JOIN sauru.establishment e ON e.cnes = mb.cnes
             WHERE mb.reference_month = @month
               AND mb.ibge6 = ANY(@ibgeCodes)
               AND ({bedFilter})
             GROUP BY TRIM(mb.ibge6), TRIM(mb.cnes), e.trade_name, e.legal_name
            HAVING COALESCE(SUM(mb.sus_beds), 0) > 0
             ORDER BY TRIM(mb.ibge6), SusBeds DESC, TRIM(mb.cnes) ASC
            """;

        var rows = await conn.QueryAsync<HospitalBedRow>(
            new CommandDefinition(
                sql,
                new
                {
                    month,
                    ibgeCodes,
                    icuCodes = OccupancyCalculator.AdultIcuBedTypeCodes
                },
                transaction: tx,
                cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<IReadOnlyList<MonthlyAdmissionPointRow>> GetAdmissionHistoryForForecastAsync(
        IReadOnlyCollection<string> ibgeCodes,
        string referenceMonth,
        string recentWindowStartMonth,
        CancellationToken ct = default)
    {
        if (ibgeCodes.Count == 0)
            return [];

        var monthSuffix = referenceMonth[4..7]; // e.g. "-06"
        const string sql = """
            SELECT TRIM(ma.ibge6) AS Ibge6,
                   TRIM(ma.reference_month) AS ReferenceMonth,
                   COALESCE(SUM(ma.admissions), 0)::int AS Admissions,
                   COALESCE(SUM(ma.patient_days), 0)::int AS PatientDays,
                   COALESCE(SUM(ma.icu_days), 0)::int AS IcuDays
              FROM sauru.monthly_admission ma
             WHERE ma.ibge6 = ANY(@ibgeCodes)
               AND ma.reference_month <= @referenceMonth
               AND (
                     ma.reference_month >= @recentWindowStartMonth
                     OR RIGHT(ma.reference_month, 3) = @monthSuffix
                   )
             GROUP BY TRIM(ma.ibge6), TRIM(ma.reference_month)
             ORDER BY TRIM(ma.ibge6), TRIM(ma.reference_month)
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<MonthlyAdmissionPointRow>(
            new CommandDefinition(
                sql,
                new
                {
                    ibgeCodes = ibgeCodes.ToArray(),
                    referenceMonth,
                    recentWindowStartMonth,
                    monthSuffix
                },
                cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<IReadOnlyDictionary<string, BedDayForecastDto>> GetBedDayForecastsAsync(
        IReadOnlyCollection<string> ibgeCodes,
        string bedType,
        string referenceMonth,
        CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await QueryBedDayForecastsAsync(conn, null, ibgeCodes, bedType, referenceMonth, ct);
    }

    private static async Task<IReadOnlyDictionary<string, BedDayForecastDto>> QueryBedDayForecastsAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction? tx,
        IReadOnlyCollection<string> ibgeCodes,
        string bedType,
        string referenceMonth,
        CancellationToken ct)
    {
        var forecasts = new Dictionary<string, BedDayForecastDto>(StringComparer.Ordinal);
        if (ibgeCodes.Count == 0) return forecasts;

        var reference = OccupancyCalculator.GetReferenceMonthStart(referenceMonth);
        var firstMonth = reference.AddMonths(1 - 12 * OccupancyCalculator.SeasonalHistoryYears)
            .ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var forecastMonth = reference.AddMonths(1).ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var bedFilter = GetBedFilterClause(bedType);
        var familyFilter = bedType == BedTypes.AdultIcu
            ? $"({bedFilter}) OR bt.description ~* '(^|[^[:alpha:]])UTI([^[:alpha:]]|$)|UNIDADE DE TERAPIA INTENSIVA'"
            : "mb.bed_group_code NOT IN ('3', '7')";
        var sql = $"""
            WITH beds AS (
                SELECT mb.ibge6, mb.reference_month,
                       SUM(mb.sus_beds) FILTER (WHERE {bedFilter})::int AS reference_beds,
                       SUM(mb.sus_beds) FILTER (WHERE {familyFilter})::int AS family_beds
                  FROM sauru.monthly_bed mb
                  LEFT JOIN sauru.bed_type_ref bt ON bt.bed_type_code = mb.bed_type_code
                 WHERE mb.ibge6 = ANY(@ibgeCodes)
                   AND mb.reference_month BETWEEN @firstMonth AND @referenceMonth
                 GROUP BY mb.ibge6, mb.reference_month
            ), admissions AS (
                SELECT ma.ibge6, ma.reference_month, SUM(ma.patient_days) AS patient_days, SUM(ma.icu_days) AS icu_days
                  FROM sauru.monthly_admission ma
                 WHERE ma.ibge6 = ANY(@ibgeCodes)
                   AND ma.reference_month BETWEEN @firstMonth AND @referenceMonth
                 GROUP BY ma.ibge6, ma.reference_month
            ), approved AS (
                SELECT direction.ibge6, SUM(direction.bed_delta)::bigint AS net_beds
                  FROM sauru.transfer_decision td
                  CROSS JOIN LATERAL (VALUES
                      (td.origin_ibge6, -td.bed_count::bigint),
                      (td.destination_ibge6, td.bed_count::bigint)
                  ) AS direction(ibge6, bed_delta)
                 WHERE td.reference_month = @referenceMonth
                   AND td.forecast_month = @forecastMonth
                   AND td.bed_type = @bedType
                   AND td.status = 'approved'
                   AND direction.ibge6 = ANY(@ibgeCodes)
                 GROUP BY direction.ibge6
            )
            SELECT TRIM(b.ibge6) AS Ibge6,
                   TRIM(b.reference_month) AS ReferenceMonth,
                   b.reference_beds AS ReferenceBeds,
                   COALESCE(b.family_beds, 0) AS FamilyBeds,
                   a.patient_days AS PatientDays,
                   a.icu_days AS IcuDays,
                   COALESCE(p.net_beds, 0) AS NetProjectedBeds
              FROM beds b
              JOIN admissions a ON a.ibge6 = b.ibge6 AND a.reference_month = b.reference_month
              LEFT JOIN approved p ON p.ibge6 = b.ibge6
             WHERE b.reference_beds > 0
            """;

        var rows = await conn.QueryAsync<MonthlyBedDayRow>(new CommandDefinition(
            sql, new { ibgeCodes = ibgeCodes.ToArray(), firstMonth, referenceMonth, forecastMonth, bedType, icuCodes = OccupancyCalculator.AdultIcuBedTypeCodes },
            transaction: tx, cancellationToken: ct));

        foreach (var municipality in rows.GroupBy(row => row.Ibge6))
        {
            var history = municipality.Select(row => new MonthlyBedDayObservation(
                OccupancyCalculator.GetReferenceMonthStart(row.ReferenceMonth),
                row.ReferenceBeds,
                OccupancyCalculator.EstimateBedDays(
                    bedType, row.PatientDays, row.IcuDays, row.ReferenceBeds, row.FamilyBeds))).ToArray();
            var projection = OccupancyCalculator.ForecastNextMonth(reference, history);
            if (projection is not null)
                forecasts.Add(municipality.Key, OccupancyCalculator.ApplyProjectedBedAdjustment(
                    projection, municipality.First().NetProjectedBeds));
        }

        return forecasts;
    }

    public async Task<IReadOnlyList<MonthlyBedPointRow>> GetRegionBedSeriesAsync(
        string regionId,
        string bedType,
        string startMonth,
        string endMonth,
        CancellationToken ct = default)
    {
        var bedFilter = GetBedFilterClause(bedType);
        var sql = $"""
            SELECT TRIM(mb.reference_month) AS ReferenceMonth,
                   TRIM(mb.ibge6) AS Ibge6,
                   SUM(CASE WHEN ({bedFilter}) THEN mb.sus_beds ELSE 0 END)::int AS TotalBeds,
                   SUM(CASE WHEN mb.bed_group_code NOT IN ('3', '7') THEN mb.sus_beds ELSE 0 END)::int AS NonIcuTotalBeds
              FROM sauru.monthly_bed mb
              JOIN sauru.municipality m ON m.ibge6 = mb.ibge6
             WHERE m.health_region_code = @regionId
               AND mb.reference_month >= @startMonth
               AND mb.reference_month <= @endMonth
             GROUP BY TRIM(mb.reference_month), TRIM(mb.ibge6)
             ORDER BY TRIM(mb.reference_month), TRIM(mb.ibge6)
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<MonthlyBedPointRow>(
            new CommandDefinition(
                sql,
                new
                {
                    regionId,
                    startMonth,
                    endMonth,
                    icuCodes = OccupancyCalculator.AdultIcuBedTypeCodes
                },
                cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<IReadOnlyList<MacroMunicipalityOccupancyRow>> GetStateMacroOccupancyAsync(
        string bedType,
        string month,
        CancellationToken ct = default)
    {
        var bedFilter = GetBedFilterClause(bedType);
        var sql = $"""
            SELECT TRIM(m.ibge6) AS Ibge6,
                   m.macro_region_code AS MacroRegionCode,
                   m.macro_region_name AS MacroRegionName,
                   COALESCE(b.total_beds, 0)::int AS TotalBeds,
                   COALESCE(b.non_icu_total_beds, 0)::int AS NonIcuTotalBeds,
                   COALESCE(a.patient_days, 0)::int AS PatientDays,
                   COALESCE(a.icu_days, 0)::int AS IcuDays,
                   COALESCE(dout.outgoing_beds, 0)::int AS ApprovedOutgoingBeds,
                   COALESCE(din.incoming_beds, 0)::int AS ApprovedIncomingBeds,
                   (a.ibge6 IS NOT NULL) AS HasAdmissionData
              FROM sauru.municipality m
              JOIN (
                    SELECT mb.ibge6,
                           SUM(CASE WHEN ({bedFilter}) THEN mb.sus_beds ELSE 0 END)::int AS total_beds,
                           SUM(CASE WHEN mb.bed_group_code NOT IN ('3', '7') THEN mb.sus_beds ELSE 0 END)::int AS non_icu_total_beds
                      FROM sauru.monthly_bed mb
                     WHERE mb.reference_month = @month
                     GROUP BY mb.ibge6
                    HAVING SUM(CASE WHEN ({bedFilter}) THEN mb.sus_beds ELSE 0 END) > 0
                   ) b ON b.ibge6 = m.ibge6
              LEFT JOIN (
                    SELECT ma.ibge6,
                           SUM(ma.patient_days)::int AS patient_days,
                           SUM(ma.icu_days)::int AS icu_days
                      FROM sauru.monthly_admission ma
                     WHERE ma.reference_month = @month
                     GROUP BY ma.ibge6
                   ) a ON a.ibge6 = m.ibge6
              LEFT JOIN (
                    SELECT td.origin_ibge6 AS ibge6,
                           SUM(td.bed_count)::int AS outgoing_beds
                      FROM sauru.transfer_decision td
                     WHERE td.reference_month = @month
                       AND td.bed_type = @bedType
                       AND td.status = 'approved'
                       AND td.forecast_month IS NULL
                     GROUP BY td.origin_ibge6
                   ) dout ON dout.ibge6 = m.ibge6
              LEFT JOIN (
                    SELECT td.destination_ibge6 AS ibge6,
                           SUM(td.bed_count)::int AS incoming_beds
                      FROM sauru.transfer_decision td
                     WHERE td.reference_month = @month
                       AND td.bed_type = @bedType
                       AND td.status = 'approved'
                       AND td.forecast_month IS NULL
                     GROUP BY td.destination_ibge6
                   ) din ON din.ibge6 = m.ibge6
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<MacroMunicipalityOccupancyRow>(
            new CommandDefinition(
                sql,
                new
                {
                    month,
                    bedType,
                    icuCodes = OccupancyCalculator.AdultIcuBedTypeCodes
                },
                cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<IReadOnlyList<DemandChapterRow>> GetDemandCompositionAsync(
        string ibge6,
        string month,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT ma.cid_chapter AS Chapter,
                   COALESCE(ref.description, 'Capítulo ' || ma.cid_chapter) AS Description,
                   COALESCE(SUM(ma.admissions), 0)::int AS Admissions
              FROM sauru.monthly_admission ma
              LEFT JOIN sauru.cid10_chapter_ref ref ON ref.chapter = ma.cid_chapter
             WHERE ma.ibge6 = @ibge6
               AND ma.reference_month = @month
             GROUP BY ma.cid_chapter, ref.description
            HAVING COALESCE(SUM(ma.admissions), 0) > 0
             ORDER BY Admissions DESC, ma.cid_chapter ASC
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<DemandChapterRow>(
            new CommandDefinition(sql, new { ibge6, month }, cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<(int InboundFlow, int OutboundFlow)> GetMunicipalityFlowsAsync(
        string ibge6,
        string month,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT COALESCE(SUM(CASE WHEN hospitalization_ibge6 = @ibge6 AND residence_ibge6 <> @ibge6 THEN admissions ELSE 0 END), 0)::int AS Inbound,
                   COALESCE(SUM(CASE WHEN residence_ibge6 = @ibge6 AND hospitalization_ibge6 <> @ibge6 THEN admissions ELSE 0 END), 0)::int AS Outbound
              FROM sauru.patient_flow
             WHERE reference_month = @month
               AND (hospitalization_ibge6 = @ibge6 OR residence_ibge6 = @ibge6)
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var row = await conn.QueryFirstAsync<(int Inbound, int Outbound)>(
            new CommandDefinition(sql, new { ibge6, month }, cancellationToken: ct));

        return (row.Inbound, row.Outbound);
    }

    public async Task<Dictionary<string, ReceiverRelationRow>> GetReceiverRelationsAsync(
        string originIbge6,
        IReadOnlyCollection<string> candidateIbgeCodes,
        string referenceMonth,
        string flowWindowStartMonth,
        CancellationToken ct = default)
    {
        if (candidateIbgeCodes.Count == 0)
            return [];

        const string sql = """
            SELECT TRIM(c.ibge6) AS DestinationIbge6,
                   d.distance_km AS DistanceKm,
                   COALESCE(f.recent_avg_flow, 0.0)::double precision AS RecentAvgFlow,
                   (f.dest_ibge6 IS NOT NULL) AS HasFlowHistory
              FROM unnest(@candidates) AS c(ibge6)
              LEFT JOIN sauru.municipality_distance d
                ON d.origin_ibge6 = @originIbge6
               AND d.destination_ibge6 = c.ibge6
              LEFT JOIN (
                    SELECT pf.hospitalization_ibge6 AS dest_ibge6,
                           AVG(pf.admissions)::double precision AS recent_avg_flow
                      FROM sauru.patient_flow pf
                     WHERE pf.residence_ibge6 = @originIbge6
                       AND pf.hospitalization_ibge6 = ANY(@candidates)
                       AND pf.reference_month >= @flowWindowStartMonth
                       AND pf.reference_month <= @referenceMonth
                     GROUP BY pf.hospitalization_ibge6
                   ) f ON f.dest_ibge6 = c.ibge6
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<ReceiverRelationRow>(
            new CommandDefinition(
                sql,
                new
                {
                    originIbge6,
                    candidates = candidateIbgeCodes.ToArray(),
                    referenceMonth,
                    flowWindowStartMonth
                },
                cancellationToken: ct));

        return rows.ToDictionary(r => r.DestinationIbge6, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<double?> GetDistanceKmAsync(
        string originIbge6,
        string destinationIbge6,
        CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await QueryDistanceKmAsync(conn, tx: null, originIbge6, destinationIbge6, ct);
    }

    private static async Task<double?> QueryDistanceKmAsync(
        NpgsqlConnection conn,
        NpgsqlTransaction? tx,
        string originIbge6,
        string destinationIbge6,
        CancellationToken ct)
    {
        const string sql = """
            SELECT distance_km
              FROM sauru.municipality_distance
             WHERE origin_ibge6 = @originIbge6
               AND destination_ibge6 = @destinationIbge6
             LIMIT 1
            """;

        return await conn.ExecuteScalarAsync<double?>(
            new CommandDefinition(sql, new { originIbge6, destinationIbge6 }, transaction: tx, cancellationToken: ct));
    }

    public async Task<TransferDecisionRecordDto> RecordTransferDecisionAsync(
        DecisionInsertParams input,
        CancellationToken ct = default)
    {
        var daysInMonth = OccupancyCalculator.GetDaysInReferenceMonth(input.ReferenceMonth);
        var lockKey = $"sauru:transfer:{input.ReferenceMonth}:{input.BedType}";

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await conn.ExecuteAsync(
            new CommandDefinition(
                "SELECT pg_advisory_xact_lock(hashtextextended(@lockKey, 0))",
                new { lockKey },
                transaction: tx,
                cancellationToken: ct));

        var pair = new[] { input.OriginIbge6, input.DestinationIbge6 };
        var snapshots = await QueryMunicipalitySnapshotsAsync(
            conn,
            tx,
            whereClause: "m.ibge6 = ANY(@pair)",
            extraParam: new { pair },
            bedType: input.BedType,
            month: input.ReferenceMonth,
            ct: ct);

        var origin = snapshots.FirstOrDefault(m => string.Equals(m.Ibge6, input.OriginIbge6, StringComparison.OrdinalIgnoreCase))
            ?? throw new NotFoundException($"Município de origem '{input.OriginIbge6}' não encontrado.");
        var destination = snapshots.FirstOrDefault(m => string.Equals(m.Ibge6, input.DestinationIbge6, StringComparison.OrdinalIgnoreCase))
            ?? throw new NotFoundException($"Município de destino '{input.DestinationIbge6}' não encontrado.");

        EnsureSameHealthRegion(origin, destination);

        var projections = await QueryBedDayForecastsAsync(conn, tx, pair, input.BedType, input.ReferenceMonth, ct);
        var evaluation = OccupancyCalculator.EvaluateProjectedTransfer(
            projections.GetValueOrDefault(origin.Ibge6),
            projections.GetValueOrDefault(destination.Ibge6),
            input.BedCount);

        if (string.Equals(input.NormalizedStatus, "approved", StringComparison.Ordinal) && !evaluation.Feasible)
        {
            throw new BusinessRuleException(
                evaluation.BlockReason ?? "Transferência bloqueada pelas regras de segurança operacional (RN-08).");
        }

        var window = evaluation.Window;
        var referenceEvaluation = window is null
            ? OccupancyCalculator.EvaluateTransfer(
                origin.BuildOccupancyIndicator(input.BedType, daysInMonth),
                destination.BuildOccupancyIndicator(input.BedType, daysInMonth),
                input.BedCount)
            : null;

        var hospitals = await QueryHospitalsAsync(
            conn,
            tx,
            [origin.Ibge6, destination.Ibge6],
            input.BedType,
            input.ReferenceMonth,
            ct);

        var originCnes = hospitals.FirstOrDefault(h => h.Ibge6 == origin.Ibge6)?.Cnes;
        var destinationCnes = hospitals.FirstOrDefault(h => h.Ibge6 == destination.Ibge6)?.Cnes;

        var distanceKm = await QueryDistanceKmAsync(conn, tx, origin.Ibge6, destination.Ibge6, ct)
            ?? OccupancyCalculator.CalculateHaversineKm(
                origin.Latitude, origin.Longitude, destination.Latitude, destination.Longitude);
        distanceKm = Math.Round(distanceKm, 1, MidpointRounding.AwayFromZero);

        const string insertSql = """
            INSERT INTO sauru.transfer_decision (
                health_region_code,
                reference_month,
                bed_type,
                origin_ibge6,
                origin_name,
                origin_cnes,
                destination_ibge6,
                destination_name,
                destination_cnes,
                bed_count,
                status,
                origin_rate_before,
                origin_rate_after,
                destination_rate_before,
                destination_rate_after,
                distance_km,
                decided_by_user_id,
                note,
                simulated,
                forecast_month
            )
            VALUES (
                @healthRegionCode,
                @referenceMonth,
                @bedType,
                @originIbge6,
                @originName,
                @originCnes,
                @destinationIbge6,
                @destinationName,
                @destinationCnes,
                @bedCount,
                @status,
                @originRateBefore,
                @originRateAfter,
                @destinationRateBefore,
                @destinationRateAfter,
                @distanceKm,
                @decidedByUserId,
                @note,
                TRUE,
                @forecastMonth
            )
            RETURNING
                id                      AS Id,
                health_region_code      AS HealthRegionId,
                TRIM(reference_month)   AS ReferenceMonth,
                bed_type                AS BedType,
                TRIM(origin_ibge6)      AS OriginId,
                origin_name             AS OriginName,
                TRIM(origin_cnes)       AS OriginCnes,
                TRIM(destination_ibge6) AS DestinationId,
                destination_name        AS DestinationName,
                TRIM(destination_cnes)  AS DestinationCnes,
                bed_count               AS BedCount,
                status                  AS Status,
                origin_rate_before      AS OriginRateBefore,
                origin_rate_after       AS OriginRateAfter,
                destination_rate_before AS DestinationRateBefore,
                destination_rate_after  AS DestinationRateAfter,
                distance_km             AS DistanceKm,
                decided_at              AS DecidedAt,
                note                    AS Note,
                simulated               AS Simulated,
                TRIM(forecast_month)    AS ForecastMonth
            """;

        var inserted = await conn.QuerySingleAsync<TransferDecisionRecordDto>(
            new CommandDefinition(
                insertSql,
                new
                {
                    healthRegionCode = origin.HealthRegionCode,
                    referenceMonth = input.ReferenceMonth,
                    bedType = input.BedType,
                    originIbge6 = origin.Ibge6,
                    originName = origin.Name,
                    originCnes,
                    destinationIbge6 = destination.Ibge6,
                    destinationName = destination.Name,
                    destinationCnes,
                    bedCount = input.BedCount,
                    status = input.NormalizedStatus,
                    originRateBefore = window?.OriginBefore.PressurePercent ?? referenceEvaluation!.OriginBefore.OccupancyRate,
                    originRateAfter = window?.OriginAfter.PressurePercent ?? referenceEvaluation!.OriginAfter.OccupancyRate,
                    destinationRateBefore = window?.DestinationBefore.PressurePercent ?? referenceEvaluation!.DestinationBefore.OccupancyRate,
                    destinationRateAfter = window?.DestinationAfter.PressurePercent ?? referenceEvaluation!.DestinationAfter.OccupancyRate,
                    forecastMonth = window?.OriginBefore.WindowStart.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                    distanceKm,
                    decidedByUserId = input.ManagerUserId,
                    note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim()
                },
                transaction: tx,
                cancellationToken: ct));

        await tx.CommitAsync(ct);
        return inserted;
    }

    public async Task<IReadOnlyList<TransferDecisionRecordDto>> GetRecentDecisionsAsync(
        string? regionId = null,
        int limit = 50,
        CancellationToken ct = default)
    {
        var safeLimit = Math.Clamp(limit, 1, 200);
        const string sql = """
            SELECT id                      AS Id,
                   health_region_code      AS HealthRegionId,
                   TRIM(reference_month)   AS ReferenceMonth,
                   bed_type                AS BedType,
                   TRIM(origin_ibge6)      AS OriginId,
                   origin_name             AS OriginName,
                   TRIM(origin_cnes)       AS OriginCnes,
                   TRIM(destination_ibge6) AS DestinationId,
                   destination_name        AS DestinationName,
                   TRIM(destination_cnes)  AS DestinationCnes,
                   bed_count               AS BedCount,
                   status                  AS Status,
                   origin_rate_before      AS OriginRateBefore,
                   origin_rate_after       AS OriginRateAfter,
                   destination_rate_before AS DestinationRateBefore,
                   destination_rate_after  AS DestinationRateAfter,
                   distance_km             AS DistanceKm,
                   decided_at              AS DecidedAt,
                   note                    AS Note,
                   simulated               AS Simulated,
                   TRIM(forecast_month)    AS ForecastMonth
              FROM sauru.transfer_decision
             WHERE (@regionId IS NULL OR health_region_code = @regionId)
             ORDER BY decided_at DESC, id DESC
             LIMIT @limit
            """;

        var normalizedRegion = string.IsNullOrWhiteSpace(regionId) ? null : regionId.Trim();
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<TransferDecisionRecordDto>(
            new CommandDefinition(sql, new { regionId = normalizedRegion, limit = safeLimit }, cancellationToken: ct));

        return rows.ToList();
    }

    private sealed record RegionalCoverageRow(
        int RegisteredMunicipalities,
        int MunicipalitiesWithBedsAndAdmissions,
        bool HasRegionalFlow);

    public async Task<RegionalDataCoverageDto> GetRegionalDataCoverageAsync(
        string regionId,
        string bedType,
        string referenceMonth,
        CancellationToken ct = default)
    {
        var bedFilter = GetBedFilterClause(bedType);
        var flowStartMonth = ForecastService.AddMonths(referenceMonth, -2);
        var sql = $"""
            WITH regional_municipalities AS (
                SELECT ibge6
                  FROM sauru.municipality
                 WHERE health_region_code = @regionId
            ),
            municipalities_with_beds AS (
                SELECT mb.ibge6
                  FROM sauru.monthly_bed mb
                  JOIN regional_municipalities m ON m.ibge6 = mb.ibge6
                 WHERE mb.reference_month = @referenceMonth
                   AND ({bedFilter})
                 GROUP BY mb.ibge6
                HAVING SUM(mb.sus_beds) > 0
            ),
            covered_municipalities AS (
                SELECT b.ibge6
                  FROM municipalities_with_beds b
                 WHERE EXISTS (
                     SELECT 1 FROM sauru.monthly_admission a
                      WHERE a.ibge6 = b.ibge6 AND a.reference_month = @referenceMonth
                 )
            )
            SELECT (SELECT COUNT(*)::int FROM regional_municipalities) AS RegisteredMunicipalities,
                   (SELECT COUNT(*)::int FROM covered_municipalities) AS MunicipalitiesWithBedsAndAdmissions,
                   EXISTS (
                       SELECT 1
                         FROM sauru.patient_flow f
                         JOIN covered_municipalities o ON o.ibge6 = f.residence_ibge6
                         JOIN covered_municipalities d ON d.ibge6 = f.hospitalization_ibge6
                        WHERE f.reference_month BETWEEN @flowStartMonth AND @referenceMonth
                          AND f.residence_ibge6 <> f.hospitalization_ibge6
                          AND f.admissions > 0
                   ) AS HasRegionalFlow
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var row = await conn.QuerySingleAsync<RegionalCoverageRow>(
            new CommandDefinition(
                sql,
                new { regionId, referenceMonth, flowStartMonth, icuCodes = OccupancyCalculator.AdultIcuBedTypeCodes },
                cancellationToken: ct));

        return new RegionalDataCoverageDto(
            RegionId: regionId,
            ReferenceMonth: referenceMonth,
            BedType: bedType,
            RegisteredMunicipalities: row.RegisteredMunicipalities,
            MunicipalitiesWithBedsAndAdmissions: row.MunicipalitiesWithBedsAndAdmissions,
            HasRegionalFlow: row.HasRegionalFlow,
            MeetsMinimumCoverage: row.MunicipalitiesWithBedsAndAdmissions >= 2 && row.HasRegionalFlow);
    }

    public async Task<DataGovernanceResponse> GetDataGovernanceAsync(
        string referenceMonth,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT dataset_name AS DatasetName,
                   source_name  AS SourceName,
                   period_label AS PeriodLabel,
                   record_count AS RecordCount,
                   status       AS Status,
                   loaded_at    AS LoadedAt,
                   load_kind AS LoadKind,
                   source_reference AS SourceReference,
                   expected_record_count AS ExpectedRecordCount
              FROM sauru.data_ingestion_log
             ORDER BY source_name ASC, dataset_name ASC
            """;

        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        var logRows = (await conn.QueryAsync<IngestionLogRow>(
            new CommandDefinition(sql, cancellationToken: ct))).ToList();

        var sources = logRows.Select(row => new DataSourceItemDto(
            Source: row.SourceName,
            Dataset: DatasetDescriptions.GetValueOrDefault(row.DatasetName, row.DatasetName),
            Period: row.PeriodLabel,
            Completeness: row.RecordCount == 0
                ? "Sem registros"
                : row.ExpectedRecordCount == row.RecordCount ? "Contagem conferida" : "Contagem não verificada",
            Kind: row.LoadKind switch
            {
                DataLoadManifest.Official => "Origem oficial declarada",
                DataLoadManifest.Synthetic => "Sintético",
                _ => "Origem não documentada"
            },
            Status: row.Status,
            RecordCount: row.RecordCount,
            SourceReference: row.SourceReference)).ToList();

        var totalLoadedRecords = logRows.Sum(r => r.RecordCount);
        DateTime? lastLoadedAt = logRows.Count > 0 ? logRows.Max(r => r.LoadedAt) : null;
        var recentDecisions = await GetRecentDecisionsAsync(regionId: null, limit: 20, ct: ct);

        return new DataGovernanceResponse(
            Sources: sources,
            TotalLoadedRecords: totalLoadedRecords,
            LastLoadedAt: lastLoadedAt,
            ReferenceMonth: referenceMonth,
            RecentDecisions: recentDecisions,
            TransparencyNotice: "A carga contém dados assistenciais agregados (RN-10). O catálogo mostra as referências declaradas na importação. Previsões e decisões de remanejamento são simuladas.");
    }

    public async Task<int> ResetDemoDecisionsAsync(CancellationToken ct = default)
    {
        await using var conn = await _dataSource.OpenConnectionAsync(ct);
        return await conn.ExecuteAsync(
            new CommandDefinition("DELETE FROM sauru.transfer_decision", cancellationToken: ct));
    }
}
