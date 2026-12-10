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

public sealed record ReceiverCandidate(
    string MunicipalityId,
    string IbgeCode,
    string MunicipalityName,
    string HealthRegionId,
    string? HospitalCnes,
    string? HospitalName,
    double DistanceKm,
    int HistoricalMonthlyFlow,
    BedOccupancyIndicatorDto CurrentIndicator);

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

    public static int GetDaysInReferenceMonth(string referenceMonth)
    {
        var normalized = NormalizeReferenceMonth(referenceMonth);
        var year = int.Parse(normalized[..4], CultureInfo.InvariantCulture);
        var month = int.Parse(normalized[5..7], CultureInfo.InvariantCulture);
        return DateTime.DaysInMonth(year, month);
    }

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
        bool simulated = false)
    {
        var safeTotal = Math.Max(0, totalBeds);
        var clampedOccupied = Math.Clamp(occupiedBeds, 0, safeTotal);
        var available = safeTotal - clampedOccupied;
        var occupancyRate = CalculateRate(clampedOccupied, safeTotal);

        return new BedOccupancyIndicatorDto(
            BedType: bedType,
            OccupancyRate: occupancyRate,
            TotalBeds: safeTotal,
            OccupiedBeds: clampedOccupied,
            AvailableBeds: available,
            Status: ClassifyStatus(occupancyRate),
            Source: source,
            Simulated: simulated);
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
        bool simulated = true)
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
            simulated: simulated);

        return new Forecast7dResult(
            ForecastAdmissions7d: forecastAdmissions7d,
            TrendPercent: trendPercent,
            ForecastIndicator: forecastIndicator,
            CalculatedAt: calculatedAt);
    }

    public static bool ShouldTriggerAlert(
        BedOccupancyIndicatorDto current,
        BedOccupancyIndicatorDto forecast7d) =>
        current.OccupancyRate > CriticalThreshold || forecast7d.OccupancyRate > CriticalThreshold;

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
                && c.CurrentIndicator.TotalBeds > 0
                && string.Equals(c.CurrentIndicator.Status, OccupancyStatuses.Normal, StringComparison.Ordinal)
                && c.CurrentIndicator.OccupancyRate < AttentionThreshold)
            .Select(c => new
            {
                Candidate = c,
                SafeCapacity = CalculateSafeReceptionCapacity(
                    c.CurrentIndicator.OccupiedBeds,
                    c.CurrentIndicator.TotalBeds)
            })
            .Where(x => x.SafeCapacity > 0)
            .OrderBy(x => x.Candidate.DistanceKm)
            .ThenBy(x => x.Candidate.CurrentIndicator.OccupancyRate)
            .ThenBy(x => x.Candidate.MunicipalityName, StringComparer.OrdinalIgnoreCase)
            .Take(MaxSuggestedReceivers)
            .Select(x => new ReceiverMunicipalityDto(
                MunicipalityId: x.Candidate.MunicipalityId,
                IbgeCode: x.Candidate.IbgeCode,
                MunicipalityName: x.Candidate.MunicipalityName,
                HospitalCnes: x.Candidate.HospitalCnes,
                HospitalName: x.Candidate.HospitalName,
                DistanceKm: Math.Round(x.Candidate.DistanceKm, 1, MidpointRounding.AwayFromZero),
                HistoricalMonthlyFlow: Math.Max(0, x.Candidate.HistoricalMonthlyFlow),
                CurrentIndicator: x.Candidate.CurrentIndicator,
                SafeReceptionCapacity: x.SafeCapacity,
                Source: "CNES + SIH/SUS + IBGE",
                Simulated: x.Candidate.CurrentIndicator.Simulated))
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
            var originSame = BuildIndicator(originCurrent.BedType, originCurrent.OccupiedBeds, originCurrent.TotalBeds, source, simulated: true);
            var destSame = BuildIndicator(destinationCurrent.BedType, destinationCurrent.OccupiedBeds, destinationCurrent.TotalBeds, source, simulated: true);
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
            var originSame = BuildIndicator(originCurrent.BedType, originCurrent.OccupiedBeds, originCurrent.TotalBeds, source, simulated: true);
            var destSame = BuildIndicator(destinationCurrent.BedType, destinationCurrent.OccupiedBeds, destinationCurrent.TotalBeds, source, simulated: true);
            return new TransferEvaluation(
                Feasible: false,
                BlockReason: "Origem e destino devem possuir o mesmo tipo de leito para o remanejamento.",
                OriginBefore: originCurrent,
                OriginAfter: originSame,
                DestinationBefore: destinationCurrent,
                DestinationAfter: destSame);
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
