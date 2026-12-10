using System.Globalization;
using System.Text.RegularExpressions;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;

namespace Sauru.Api.Services;

public sealed record Forecast7dResult(
    int ForecastAdmissions7d,
    double TrendPercent,
    BedOccupancyIndicatorDto ForecastIndicator,
    DateTime CalculatedAt);

public sealed record MonthlyBedDayObservation(DateOnly Month, int ReferenceBeds, double EstimatedBedDays);

public sealed record ReceiverCandidate(
    string MunicipalityId,
    string IbgeCode,
    string MunicipalityName,
    string HealthRegionId,
    string? HospitalCnes,
    string? HospitalName,
    double DistanceKm,
    double HistoricalMonthlyFlow,
    BedOccupancyIndicatorDto CurrentIndicator,
    BedDayForecastDto? ProjectedDemand,
    bool HasFlowHistory);

public sealed record ProjectedTransferEvaluation(bool Feasible, string? BlockReason, TransferWindowDto? Window);

public sealed record TransferEvaluation(
    bool Feasible,
    string? BlockReason,
    BedOccupancyIndicatorDto OriginBefore,
    BedOccupancyIndicatorDto OriginAfter,
    BedOccupancyIndicatorDto DestinationBefore,
    BedOccupancyIndicatorDto DestinationAfter);

public static partial class OccupancyCalculator
{
    public const double AttentionThreshold = 75.0;
    public const double CriticalThreshold = 85.0;
    public const int MaxSuggestedReceivers = 3;
    internal const int SeasonalHistoryYears = 3;

    // RN-02: CNES bed codes for Adult ICU and Clinical beds
    public static readonly string[] AdultIcuBedTypeCodes = ["51", "61", "74", "75", "76", "85", "86"];
    public const string ClinicalBedGroupCode = "2";

    [GeneratedRegex(@"^\d{4}-(0[1-9]|1[0-2])$", RegexOptions.CultureInvariant)]
    private static partial Regex ReferenceMonthRegex();

    public static string NormalizeBedType(string? bedType, string defaultBedType = BedTypes.AdultIcu)
    {
        if (string.IsNullOrWhiteSpace(bedType))
            return defaultBedType;

        var normalized = bedType.Trim().ToLowerInvariant();
        return normalized switch
        {
            BedTypes.AdultIcu => BedTypes.AdultIcu,
            BedTypes.Clinical => BedTypes.Clinical,
            _ => throw new BusinessRuleException(
                $"Tipo de leito inválido: '{bedType}'. Valores suportados no MVP: '{BedTypes.AdultIcu}' ou '{BedTypes.Clinical}'.")
        };
    }

    public static string NormalizeReferenceMonth(string? month, string defaultMonth = "2026-06")
    {
        var candidate = string.IsNullOrWhiteSpace(month) ? defaultMonth : month.Trim();
        if (!ReferenceMonthRegex().IsMatch(candidate))
            throw new BusinessRuleException(
                $"Mês de referência inválido: '{candidate}'. Utilize o formato AAAA-MM (ex.: 2026-06).");

        return candidate;
    }

    internal static DateOnly GetReferenceMonthStart(string referenceMonth)
    {
        var normalized = NormalizeReferenceMonth(referenceMonth);
        var year = int.Parse(normalized[..4], CultureInfo.InvariantCulture);
        var month = int.Parse(normalized[5..7], CultureInfo.InvariantCulture);
        return new DateOnly(year, month, 1);
    }

    public static int GetDaysInReferenceMonth(string referenceMonth)
    {
        var month = GetReferenceMonthStart(referenceMonth);
        return DateTime.DaysInMonth(month.Year, month.Month);
    }

    public static double EstimateBedDays(
        string bedType, long patientDays, long icuDays, int selectedBeds, int familyBeds)
    {
        if (selectedBeds <= 0) return 0;

        var recordedDays = bedType == BedTypes.AdultIcu
            ? Math.Max(0L, icuDays)
            : Math.Max(0L, patientDays - Math.Max(0L, icuDays));
        return recordedDays * (selectedBeds / (double)Math.Max(selectedBeds, familyBeds));
    }

    public static BedDayForecastDto? ForecastNextMonth(
        DateOnly referenceMonth,
        IReadOnlyList<MonthlyBedDayObservation> history)
    {
        var byMonth = history
            .Where(o => o.Month <= referenceMonth && o.ReferenceBeds > 0)
            .ToDictionary(o => o.Month, o => (
                Beds: o.ReferenceBeds,
                DailyDemand: o.EstimatedBedDays / DateTime.DaysInMonth(o.Month.Year, o.Month.Month)));
        if (!byMonth.TryGetValue(referenceMonth, out var baseline)) return null;

        var windowStart = referenceMonth.AddMonths(1);
        var windowDays = DateTime.DaysInMonth(windowStart.Year, windowStart.Month);
        var seasonal = byMonth
            .Where(o => o.Key.Month == windowStart.Month && o.Key.Year >= windowStart.Year - SeasonalHistoryYears)
            .Select(o => o.Value.DailyDemand)
            .ToArray();
        var recent = byMonth.Keys.Where(month => month >= referenceMonth.AddMonths(-2)).ToArray();
        var dailyDemand = seasonal.Length == 0
            ? recent.Average(month => byMonth[month].DailyDemand)
            : seasonal.Average();

        if (seasonal.Length > 0)
        {
            // Compare each recent month with the same month a year earlier to avoid mixing seasons.
            var comparable = recent.Where(month => month.Year > 1 && byMonth.ContainsKey(month.AddYears(-1))).ToArray();
            var previousYear = comparable.Sum(month => byMonth[month.AddYears(-1)].DailyDemand);
            if (previousYear > 0)
            {
                var currentYear = comparable.Sum(month => byMonth[month].DailyDemand);
                dailyDemand *= Math.Clamp(currentYear / previousYear, 0.70, 1.40);
            }
        }

        var demand = (long)Math.Round(dailyDemand * windowDays, MidpointRounding.AwayFromZero);
        return BuildBedDayForecast(
            windowStart, new DateOnly(windowStart.Year, windowStart.Month, windowDays),
            referenceMonth.ToString("yyyy-MM", CultureInfo.InvariantCulture), baseline.Beds, demand, seasonal.Length);
    }

    private static BedDayForecastDto BuildBedDayForecast(
        DateOnly windowStart, DateOnly windowEnd, string capacityReferenceMonth,
        int referenceBeds, long demand, int seasonalMonths)
    {
        var capacity = (long)referenceBeds * (windowEnd.DayNumber - windowStart.DayNumber + 1);
        var pressure = 100.0 * demand / capacity;
        return new BedDayForecastDto(
            windowStart, windowEnd, "mensal", capacityReferenceMonth, referenceBeds, demand, capacity,
            Math.Max(0L, capacity - demand), Math.Max(0L, demand - capacity), pressure,
            ClassifyStatus(pressure), seasonalMonths);
    }

    public static int GetWindowDays(BedDayForecastDto projection) =>
        projection.WindowEnd.DayNumber - projection.WindowStart.DayNumber + 1;

    public static BedDayForecastDto ApplyProjectedBedAdjustment(BedDayForecastDto projection, long bedCount)
    {
        if (bedCount == 0) return projection;

        var demand = Math.Max(0L, projection.DemandBedDays + bedCount * GetWindowDays(projection));
        return BuildBedDayForecast(
            projection.WindowStart, projection.WindowEnd, projection.CapacityReferenceMonth,
            projection.ReferenceBeds, demand, projection.SeasonalMonths);
    }

    public static ProjectedTransferEvaluation EvaluateProjectedTransfer(
        BedDayForecastDto? origin, BedDayForecastDto? destination, int bedCount)
    {
        if (bedCount <= 0)
            return new(false, "A quantidade de leitos a remanejar deve ser maior que zero.", null);

        if (origin is null || destination is null || origin.WindowStart != destination.WindowStart
            || origin.WindowEnd != destination.WindowEnd)
        {
            return new(false, "Faltam projeções de demanda e capacidade da origem e do destino na mesma janela mensal.", null);
        }

        var transferredDays = (long)bedCount * GetWindowDays(origin);
        if (transferredDays > origin.DemandBedDays)
            return new(false, "O remanejamento solicitado supera a demanda projetada da origem na janela.", null);

        var originAfter = ApplyProjectedBedAdjustment(origin, -bedCount);
        var destinationAfter = ApplyProjectedBedAdjustment(destination, bedCount);
        var destinationBelowLimit = destinationAfter.DemandBedDays <= MaxSafeProjectedDemand(destinationAfter);
        var window = new TransferWindowDto(
            transferredDays, origin, originAfter, destination, destinationAfter,
            origin.Status == OccupancyStatuses.Critical && originAfter.Status != OccupancyStatuses.Critical,
            destinationBelowLimit);

        return destinationBelowLimit
            ? new(true, null, window)
            : new(false, "O destino atingiria ou ultrapassaria 85% da capacidade na janela projetada (RN-08).", window);
    }

    private static long MaxSafeProjectedDemand(BedDayForecastDto projection) =>
        ((long)CriticalThreshold * projection.CapacityBedDays - 1) / 100;

    public static int CalculateSafeReceptionCapacity(BedDayForecastDto projection) =>
        (int)Math.Max(0L, (MaxSafeProjectedDemand(projection) - projection.DemandBedDays) / GetWindowDays(projection));

    public static double CalculateRate(int occupiedBeds, int totalBeds)
    {
        var safeTotal = Math.Max(0, totalBeds);
        if (safeTotal == 0)
            return 0.0;

        var clampedOccupied = Math.Clamp(occupiedBeds, 0, safeTotal);
        return Math.Round(clampedOccupied * 100.0 / safeTotal, 1, MidpointRounding.AwayFromZero);
    }

    public static BedOccupancyIndicatorDto BuildIndicator(
        string bedType,
        int occupiedBeds,
        int totalBeds,
        string source = "CNES + SIH/SUS",
        bool simulated = false,
        bool hasOccupancyData = true)
    {
        var safeTotal = Math.Max(0, totalBeds);
        var hasData = hasOccupancyData && safeTotal > 0;
        var clampedOccupied = hasData ? Math.Clamp(occupiedBeds, 0, safeTotal) : 0;
        var available = hasData ? safeTotal - clampedOccupied : 0;
        var occupancyRate = CalculateRate(clampedOccupied, safeTotal);

        return new BedOccupancyIndicatorDto(
            BedType: bedType,
            OccupancyRate: occupancyRate,
            TotalBeds: safeTotal,
            OccupiedBeds: clampedOccupied,
            AvailableBeds: available,
            Status: hasData ? ClassifyStatus(occupancyRate) : OccupancyStatuses.NoData,
            Source: source,
            Simulated: simulated,
            HasOccupancyData: hasData);
    }

    public static string ClassifyStatus(double occupancyRate)
    {
        if (occupancyRate > CriticalThreshold)
            return OccupancyStatuses.Critical;

        if (occupancyRate >= AttentionThreshold)
            return OccupancyStatuses.Attention;

        return OccupancyStatuses.Normal;
    }

    public static Forecast7dResult ForecastNext7Days(
        string bedType,
        int totalBeds,
        int currentOccupiedBeds,
        int currentMonthAdmissions,
        double historicalSameMonthAvgAdmissions,
        double recentTrendRatio,
        int daysInMonth,
        DateTime calculatedAt,
        string source = "SIH/SUS + CNES",
        bool simulated = true,
        bool hasOccupancyData = true)
    {
        var safeDays = daysInMonth > 0 ? daysInMonth : 30;
        var effectiveTrendRatio = recentTrendRatio > 0.0 ? recentTrendRatio : 1.0;

        var baseMonthlyAdmissions = historicalSameMonthAvgAdmissions > 0.0
            ? historicalSameMonthAvgAdmissions
            : Math.Max(0, currentMonthAdmissions);

        var forecastAdmissions7d = Math.Max(
            0,
            (int)Math.Round(baseMonthlyAdmissions * effectiveTrendRatio * (7.0 / safeDays), MidpointRounding.AwayFromZero));

        var trendPercent = Math.Round((effectiveTrendRatio - 1.0) * 100.0, 1, MidpointRounding.AwayFromZero);

        var clampedCurrentOccupied = Math.Clamp(currentOccupiedBeds, 0, Math.Max(0, totalBeds));
        var projectedOccupied = (int)Math.Round(
            clampedCurrentOccupied * effectiveTrendRatio,
            MidpointRounding.AwayFromZero);

        var forecastIndicator = BuildIndicator(
            bedType: bedType,
            occupiedBeds: projectedOccupied,
            totalBeds: totalBeds,
            source: source,
            simulated: simulated,
            hasOccupancyData: hasOccupancyData);

        return new Forecast7dResult(
            ForecastAdmissions7d: forecastAdmissions7d,
            TrendPercent: trendPercent,
            ForecastIndicator: forecastIndicator,
            CalculatedAt: calculatedAt);
    }

    public static bool ShouldTriggerAlert(
        BedOccupancyIndicatorDto current,
        BedOccupancyIndicatorDto forecast7d) =>
        (current.HasOccupancyData && current.OccupancyRate > CriticalThreshold)
        || (forecast7d.HasOccupancyData && forecast7d.OccupancyRate > CriticalThreshold);

    public static IReadOnlyList<ReceiverMunicipalityDto> SelectReceivers(
        string originMunicipalityId,
        string originHealthRegionId,
        string bedType,
        IEnumerable<ReceiverCandidate> candidates)
    {
        return candidates
            .Where(c =>
                !string.Equals(c.MunicipalityId, originMunicipalityId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(c.HealthRegionId, originHealthRegionId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(c.CurrentIndicator.BedType, bedType, StringComparison.OrdinalIgnoreCase)
                && c.ProjectedDemand?.Status == OccupancyStatuses.Normal)
            .Select(c => new
            {
                Candidate = c,
                SafeCapacity = CalculateSafeReceptionCapacity(c.ProjectedDemand!)
            })
            .Where(x => x.SafeCapacity > 0)
            .OrderByDescending(x => x.Candidate.HasFlowHistory ? x.Candidate.HistoricalMonthlyFlow : 0)
            .ThenBy(x => x.Candidate.DistanceKm)
            .ThenBy(x => x.Candidate.ProjectedDemand!.PressurePercent)
            .ThenBy(x => x.Candidate.MunicipalityName, StringComparer.OrdinalIgnoreCase)
            .Take(MaxSuggestedReceivers)
            .Select(x => new ReceiverMunicipalityDto(
                MunicipalityId: x.Candidate.MunicipalityId,
                IbgeCode: x.Candidate.IbgeCode,
                MunicipalityName: x.Candidate.MunicipalityName,
                HospitalCnes: x.Candidate.HospitalCnes,
                HospitalName: x.Candidate.HospitalName,
                DistanceKm: Math.Round(x.Candidate.DistanceKm, 1, MidpointRounding.AwayFromZero),
                HistoricalMonthlyFlow: (int)Math.Round(
                    Math.Max(0, x.Candidate.HistoricalMonthlyFlow), MidpointRounding.AwayFromZero),
                CurrentIndicator: x.Candidate.CurrentIndicator,
                SafeReceptionCapacity: x.SafeCapacity,
                Source: "CNES + SIH/SUS + IBGE",
                Simulated: true,
                ProjectedDemand: x.Candidate.ProjectedDemand,
                HasFlowHistory: x.Candidate.HasFlowHistory,
                RankingReason: x.Candidate.HasFlowHistory
                    ? string.Format(CultureInfo.GetCultureInfo("pt-BR"),
                        "Média observada de {0:0.##} internações por mês da origem para o destino nas três competências consultadas. A ordem usa distância e pressão projetada nos empates.",
                        x.Candidate.HistoricalMonthlyFlow)
                    : "Sem histórico de fluxo da origem para o destino nas três competências consultadas. A posição usa a distância e a pressão projetada."))
            .ToList();
    }

    public static int CalculateSafeReceptionCapacity(
        int destinationOccupiedBeds,
        int destinationTotalBeds)
    {
        if (destinationTotalBeds <= 0)
            return 0;

        var occupied = Math.Clamp(destinationOccupiedBeds, 0, destinationTotalBeds);
        var maxAllowedOccupied = (int)Math.Ceiling(destinationTotalBeds * (CriticalThreshold / 100.0)) - 1;

        while (maxAllowedOccupied > 0
               && Math.Round(maxAllowedOccupied * 100.0 / destinationTotalBeds, 1, MidpointRounding.AwayFromZero) >= CriticalThreshold)
        {
            maxAllowedOccupied--;
        }

        return Math.Max(0, maxAllowedOccupied - occupied);
    }

    public static TransferEvaluation EvaluateTransfer(
        BedOccupancyIndicatorDto originCurrent,
        BedOccupancyIndicatorDto destinationCurrent,
        int bedCount,
        string source = "Simulação SAURU (CNES + SIH/SUS)")
    {
        if (bedCount <= 0)
        {
            var originSame = originCurrent with { Source = source, Simulated = true };
            var destSame = destinationCurrent with { Source = source, Simulated = true };
            return new TransferEvaluation(
                Feasible: false,
                BlockReason: "A quantidade de leitos a transferir deve ser maior que zero.",
                OriginBefore: originCurrent,
                OriginAfter: originSame,
                DestinationBefore: destinationCurrent,
                DestinationAfter: destSame);
        }

        if (!string.Equals(originCurrent.BedType, destinationCurrent.BedType, StringComparison.OrdinalIgnoreCase))
        {
            var originSame = originCurrent with { Source = source, Simulated = true };
            var destSame = destinationCurrent with { Source = source, Simulated = true };
            return new TransferEvaluation(
                Feasible: false,
                BlockReason: "Origem e destino devem possuir o mesmo tipo de leito para o remanejamento.",
                OriginBefore: originCurrent,
                OriginAfter: originSame,
                DestinationBefore: destinationCurrent,
                DestinationAfter: destSame);
        }

        if ((originCurrent.TotalBeds > 0 && !originCurrent.HasOccupancyData)
            || (destinationCurrent.TotalBeds > 0 && !destinationCurrent.HasOccupancyData))
        {
            return new TransferEvaluation(
                Feasible: false,
                BlockReason: "Faltam dados de ocupação da origem ou do destino nesta competência.",
                OriginBefore: originCurrent,
                OriginAfter: originCurrent with { Source = source, Simulated = true },
                DestinationBefore: destinationCurrent,
                DestinationAfter: destinationCurrent with { Source = source, Simulated = true });
        }

        var rawOriginAfter = originCurrent.OccupiedBeds - bedCount;
        var rawDestAfter = destinationCurrent.OccupiedBeds + bedCount;

        var originAfter = BuildIndicator(originCurrent.BedType, rawOriginAfter, originCurrent.TotalBeds, source, simulated: true);
        var destAfter = BuildIndicator(destinationCurrent.BedType, rawDestAfter, destinationCurrent.TotalBeds, source, simulated: true);

        if (destinationCurrent.TotalBeds <= 0)
        {
            return new TransferEvaluation(
                Feasible: false,
                BlockReason: "O município de destino não possui leitos SUS cadastrados para este tipo de leito.",
                OriginBefore: originCurrent,
                OriginAfter: originAfter,
                DestinationBefore: destinationCurrent,
                DestinationAfter: destAfter);
        }

        if (bedCount > originCurrent.OccupiedBeds)
        {
            return new TransferEvaluation(
                Feasible: false,
                BlockReason: $"A origem possui apenas {originCurrent.OccupiedBeds} leito(s) ocupado(s) disponível(is) para remanejamento.",
                OriginBefore: originCurrent,
                OriginAfter: originAfter,
                DestinationBefore: destinationCurrent,
                DestinationAfter: destAfter);
        }

        if (bedCount > destinationCurrent.AvailableBeds)
        {
            return new TransferEvaluation(
                Feasible: false,
                BlockReason: $"O destino possui apenas {destinationCurrent.AvailableBeds} leito(s) livre(s), insuficiente para receber {bedCount} leito(s).",
                OriginBefore: originCurrent,
                OriginAfter: originAfter,
                DestinationBefore: destinationCurrent,
                DestinationAfter: destAfter);
        }

        var exactDestRate = rawDestAfter * 100.0 / destinationCurrent.TotalBeds;
        if (destAfter.OccupancyRate >= CriticalThreshold || exactDestRate >= CriticalThreshold)
        {
            return new TransferEvaluation(
                Feasible: false,
                BlockReason: string.Format(
                    CultureInfo.GetCultureInfo("pt-BR"),
                    "Transferência bloqueada (RN-08): o município de destino atingiria {0:0.0}% de ocupação, alcançando ou ultrapassando o limite crítico de 85,0%.",
                    destAfter.OccupancyRate),
                OriginBefore: originCurrent,
                OriginAfter: originAfter,
                DestinationBefore: destinationCurrent,
                DestinationAfter: destAfter);
        }

        return new TransferEvaluation(
            Feasible: true,
            BlockReason: null,
            OriginBefore: originCurrent,
            OriginAfter: originAfter,
            DestinationBefore: destinationCurrent,
            DestinationAfter: destAfter);
    }

    public static double CalculateHaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusKm = 6371.0;
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var rLat1 = ToRadians(lat1);
        var rLat2 = ToRadians(lat2);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(rLat1) * Math.Cos(rLat2) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Math.Round(earthRadiusKm * c, 1, MidpointRounding.AwayFromZero);
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
}
