using System.Globalization;
using Sauru.Api.Contracts;
using Sauru.Api.Data;
using Sauru.Api.Infra;

namespace Sauru.Api.Services;

public interface IForecastService
{
    Task<IReadOnlyList<RegionSummaryDto>> GetRegionsAsync(
        string? bedType = null,
        string? month = null,
        CancellationToken ct = default);

    Task<RegionalOverviewResponse> GetRegionalOverviewAsync(
        string regionId,
        string? bedType = null,
        string? month = null,
        CancellationToken ct = default);

    Task<MunicipalityForecastResponse> GetMunicipalityForecastAsync(
        string regionId,
        string? municipalityId = null,
        string? bedType = null,
        string? month = null,
        CancellationToken ct = default);

    Task<MunicipalityDetailResponse> GetMunicipalityDetailAsync(
        string municipalityId,
        string? bedType = null,
        string? month = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<MunicipalityLookupDto>> GetMunicipalityCatalogAsync(
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<MunicipalityLookupDto>>([]);
}

public class ForecastService(
    HealthRepository repository,
    IConfiguration configuration) : IForecastService
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private static readonly string[] MonthAbbreviationsPtBr =
        ["Jan", "Fev", "Mar", "Abr", "Mai", "Jun", "Jul", "Ago", "Set", "Out", "Nov", "Dez"];

    private sealed record MacroHubDefinition(
        string Hub,
        string MacroRegionLabel,
        string PrimaryRegionId,
        string[] MacroRegionCodes);

    private static readonly MacroHubDefinition[] MacroHubs =
    [
        new("Chapecó", "Grande Oeste", "42002", ["4213"]),
        new("Lages", "Meio Oeste e Serra", "42008", ["4217", "4218"]),
        new("Joinville", "Planalto Norte e Nordeste", "42011", ["4211"]),
        new("Blumenau", "Vale e Foz do Itajaí", "42006", ["4215", "4216"]),
        new("Florianópolis", "Grande Florianópolis", "42007", ["4214"]),
        new("Criciúma", "Sul", "42015", ["4210"])
    ];

    private readonly HealthRepository _repository = repository;
    private readonly IConfiguration _configuration = configuration;

    private string DefaultBedType => _configuration["Sauru:DefaultBedType"] ?? BedTypes.AdultIcu;
    private string DefaultMonth => _configuration["Sauru:DefaultMonth"] ?? "2026-06";

    public async Task<IReadOnlyList<RegionSummaryDto>> GetRegionsAsync(
        string? bedType = null,
        string? month = null,
        CancellationToken ct = default)
    {
        var effectiveBedType = OccupancyCalculator.NormalizeBedType(bedType, DefaultBedType);
        var effectiveMonth = OccupancyCalculator.NormalizeReferenceMonth(month, DefaultMonth);
        return await _repository.GetRegionsAsync(effectiveBedType, effectiveMonth, ct);
    }

    public Task<IReadOnlyList<MunicipalityLookupDto>> GetMunicipalityCatalogAsync(
        CancellationToken ct = default) =>
        _repository.GetMunicipalityCatalogAsync(ct);

    public async Task<RegionalOverviewResponse> GetRegionalOverviewAsync(
        string regionId,
        string? bedType = null,
        string? month = null,
        CancellationToken ct = default)
    {
        var normalizedRegion = (regionId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedRegion))
            throw new BusinessRuleException("O código da região de saúde é obrigatório.");

        var effectiveBedType = OccupancyCalculator.NormalizeBedType(bedType, DefaultBedType);
        var effectiveMonth = OccupancyCalculator.NormalizeReferenceMonth(month, DefaultMonth);
        var daysInMonth = OccupancyCalculator.GetDaysInReferenceMonth(effectiveMonth);
        var calculatedAt = DateTime.UtcNow;

        var region = await _repository.GetRegionAsync(normalizedRegion, effectiveBedType, effectiveMonth, ct)
            ?? throw new NotFoundException($"Região de saúde '{normalizedRegion}' não encontrada.");

        var snapshots = await _repository.GetRegionMunicipalitySnapshotsAsync(
            normalizedRegion, effectiveBedType, effectiveMonth, ct);

        var withBeds = snapshots.Where(s => s.TotalBeds > 0).ToList();
        var allRegionIbges = snapshots.Select(s => s.Ibge6).ToArray();
        var withBedsIbges = withBeds.Select(s => s.Ibge6).ToArray();

        var seriesStartMonth = AddMonths(effectiveMonth, -6);

        var hospitalsTask = _repository.GetHospitalsForMunicipalitiesAsync(withBedsIbges, effectiveBedType, effectiveMonth, ct);
        var historyTask = _repository.GetAdmissionHistoryForForecastAsync(allRegionIbges, effectiveMonth, seriesStartMonth, ct);
        var bedSeriesTask = _repository.GetRegionBedSeriesAsync(normalizedRegion, effectiveBedType, seriesStartMonth, effectiveMonth, ct);
        var macroRowsTask = _repository.GetStateMacroOccupancyAsync(effectiveBedType, effectiveMonth, ct);

        await Task.WhenAll(hospitalsTask, historyTask, bedSeriesTask, macroRowsTask);

        var hospitalsByIbge = hospitalsTask.Result
            .GroupBy(h => h.Ibge6, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var historyByIbge = historyTask.Result
            .GroupBy(h => h.Ibge6, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var municipalities = new List<MunicipalityDto>(withBeds.Count);
        var alerts = new List<OverloadAlertDto>();

        foreach (var snap in withBeds)
        {
            var (occupiedBeds, hasAdjustment) = HealthRepository.ComputeEffectiveOccupied(
                snap.TotalBeds, snap.NonIcuTotalBeds, snap.PatientDays, snap.IcuDays,
                snap.ApprovedOutgoingBeds, snap.ApprovedIncomingBeds, effectiveBedType, daysInMonth);

            var currentIndicator = OccupancyCalculator.BuildIndicator(
                effectiveBedType,
                occupiedBeds,
                snap.TotalBeds,
                source: "CNES + SIH/SUS",
                simulated: hasAdjustment);

            var munHistory = historyByIbge.GetValueOrDefault(snap.Ibge6, []);
            var (historicalSameMonthAvg, recentTrendRatio) = ComputeHistoricalAndTrend(
                munHistory, effectiveMonth, snap.Admissions);

            var forecast = OccupancyCalculator.ForecastNext7Days(
                bedType: effectiveBedType,
                totalBeds: snap.TotalBeds,
                currentOccupiedBeds: occupiedBeds,
                currentMonthAdmissions: snap.Admissions,
                historicalSameMonthAvgAdmissions: historicalSameMonthAvg,
                recentTrendRatio: recentTrendRatio,
                daysInMonth: daysInMonth,
                calculatedAt: calculatedAt);

            var hospitalRows = hospitalsByIbge.GetValueOrDefault(snap.Ibge6, []);
            var hospitalDtos = BuildHospitalSummaries(hospitalRows, effectiveBedType, occupiedBeds, hasAdjustment);
            var primaryHospital = hospitalDtos.FirstOrDefault();

            municipalities.Add(new MunicipalityDto(
                MunicipalityId: snap.Ibge6,
                IbgeCode: snap.Ibge6,
                Ibge7Code: snap.Ibge7,
                Name: snap.Name,
                HealthRegionId: snap.HealthRegionCode,
                HealthRegionName: snap.HealthRegionName,
                MacroRegionName: snap.MacroRegionName,
                Latitude: snap.Latitude,
                Longitude: snap.Longitude,
                HospitalCnes: primaryHospital?.Cnes,
                HospitalName: primaryHospital?.Name,
                Hospitals: hospitalDtos,
                CurrentIndicator: currentIndicator,
                Forecast7dIndicator: forecast.ForecastIndicator,
                TrendPercent: forecast.TrendPercent,
                Population: snap.Population,
                MonthlyAdmissions: snap.Admissions,
                Source: "CNES + SIH/SUS + IBGE",
                Simulated: hasAdjustment));

            if (OccupancyCalculator.ShouldTriggerAlert(currentIndicator, forecast.ForecastIndicator))
            {
                alerts.Add(new OverloadAlertDto(
                    AlertId: $"{snap.Ibge6}-{effectiveBedType}-{effectiveMonth}",
                    MunicipalityId: snap.Ibge6,
                    IbgeCode: snap.Ibge6,
                    MunicipalityName: snap.Name,
                    HospitalCnes: primaryHospital?.Cnes,
                    HospitalName: primaryHospital?.Name,
                    BedType: effectiveBedType,
                    Reason: BuildAlertReason(currentIndicator, forecast),
                    CurrentIndicator: currentIndicator,
                    Forecast7dIndicator: forecast.ForecastIndicator,
                    ForecastAdmissions7d: forecast.ForecastAdmissions7d,
                    CalculatedAt: calculatedAt,
                    Source: "CNES + SIH/SUS",
                    Simulated: hasAdjustment || currentIndicator.OccupancyRate <= OccupancyCalculator.CriticalThreshold));
            }
        }

        var orderedMunicipalities = municipalities
            .OrderByDescending(m => m.CurrentIndicator.OccupancyRate)
            .ThenByDescending(m => m.Forecast7dIndicator.OccupancyRate)
            .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var orderedAlerts = alerts
            .OrderByDescending(a => Math.Max(a.CurrentIndicator.OccupancyRate, a.Forecast7dIndicator.OccupancyRate))
            .ThenByDescending(a => a.CurrentIndicator.OccupancyRate)
            .ThenBy(a => a.MunicipalityName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var totalBeds = orderedMunicipalities.Sum(m => m.CurrentIndicator.TotalBeds);
        var occupiedTotal = orderedMunicipalities.Sum(m => m.CurrentIndicator.OccupiedBeds);
        var regionalIndicator = OccupancyCalculator.BuildIndicator(effectiveBedType, occupiedTotal, totalBeds);

        var capacitySeries = BuildCapacitySeries(
            seriesStartMonth,
            effectiveMonth,
            effectiveBedType,
            bedSeriesTask.Result,
            historyTask.Result,
            currentMonthBeds: totalBeds,
            currentMonthOccupied: occupiedTotal,
            currentMonthAdmissions: snapshots.Sum(s => s.Admissions));

        var occupancyDeltaPp = capacitySeries.Count >= 2
            ? Math.Round(capacitySeries[^1].OccupancyRate - capacitySeries[^2].OccupancyRate, 1, MidpointRounding.AwayFromZero)
            : 0.0;

        var territoryMap = BuildMacroTerritories(macroRowsTask.Result, effectiveBedType, daysInMonth);

        var kpis = new RegionalKpisDto(
            OccupancyRate: regionalIndicator.OccupancyRate,
            TotalBeds: regionalIndicator.TotalBeds,
            OccupiedBeds: regionalIndicator.OccupiedBeds,
            AvailableBeds: regionalIndicator.AvailableBeds,
            MunicipalitiesAtRisk: orderedMunicipalities.Count(m =>
                m.CurrentIndicator.Status != OccupancyStatuses.Normal
                || m.Forecast7dIndicator.Status != OccupancyStatuses.Normal),
            TotalMunicipalities: region.TotalMunicipalities,
            ActiveAlerts: orderedAlerts.Count,
            CriticalAlerts: orderedAlerts.Count,
            MonthlyAdmissions: snapshots.Sum(s => s.Admissions),
            OccupancyDeltaPp: occupancyDeltaPp);

        return new RegionalOverviewResponse(
            Region: region,
            BedType: effectiveBedType,
            ReferenceMonth: effectiveMonth,
            UpdatedAt: calculatedAt,
            Kpis: kpis,
            Alerts: orderedAlerts,
            Municipalities: orderedMunicipalities,
            CapacitySeries: capacitySeries,
            TerritoryMap: territoryMap,
            Source: "CNES + SIH/SUS + IBGE",
            Simulated: orderedMunicipalities.Any(m => m.Simulated));
    }

    public async Task<MunicipalityForecastResponse> GetMunicipalityForecastAsync(
        string regionId,
        string? municipalityId = null,
        string? bedType = null,
        string? month = null,
        CancellationToken ct = default)
    {
        var normalizedRegion = (regionId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedRegion))
            throw new BusinessRuleException("O código da região de saúde é obrigatório.");

        var effectiveBedType = OccupancyCalculator.NormalizeBedType(bedType, DefaultBedType);
        var effectiveMonth = OccupancyCalculator.NormalizeReferenceMonth(month, DefaultMonth);
        var daysInMonth = OccupancyCalculator.GetDaysInReferenceMonth(effectiveMonth);
        var calculatedAt = DateTime.UtcNow;

        var region = await _repository.GetRegionAsync(normalizedRegion, effectiveBedType, effectiveMonth, ct)
            ?? throw new NotFoundException($"Região de saúde '{normalizedRegion}' não encontrada.");

        var regionSnapshots = await _repository.GetRegionMunicipalitySnapshotsAsync(
            normalizedRegion, effectiveBedType, effectiveMonth, ct);

        MunicipalitySnapshotRow? target;
        if (!string.IsNullOrWhiteSpace(municipalityId))
        {
            var trimmedMun = municipalityId.Trim();
            target = regionSnapshots.FirstOrDefault(s => string.Equals(s.Ibge6, trimmedMun, StringComparison.OrdinalIgnoreCase))
                ?? await _repository.GetMunicipalitySnapshotAsync(trimmedMun, effectiveBedType, effectiveMonth, ct)
                ?? throw new NotFoundException($"Município '{trimmedMun}' não encontrado.");
        }
        else
        {
            target = regionSnapshots
                .Where(s => s.TotalBeds > 0)
                .OrderByDescending(s =>
                {
                    var (occ, _) = HealthRepository.ComputeEffectiveOccupied(
                        s.TotalBeds, s.NonIcuTotalBeds, s.PatientDays, s.IcuDays,
                        s.ApprovedOutgoingBeds, s.ApprovedIncomingBeds, effectiveBedType, daysInMonth);
                    return OccupancyCalculator.BuildIndicator(effectiveBedType, occ, s.TotalBeds).OccupancyRate;
                })
                .ThenByDescending(s => s.Admissions)
                .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault()
                ?? regionSnapshots.FirstOrDefault()
                ?? throw new NotFoundException($"Nenhum município encontrado para a região '{normalizedRegion}'.");
        }

        var observedStartMonth = AddMonths(effectiveMonth, -5);
        var flowStartMonth = AddMonths(effectiveMonth, -2);

        var regionCandidateSnapshots = regionSnapshots
            .Where(s => !string.Equals(s.Ibge6, target.Ibge6, StringComparison.OrdinalIgnoreCase) && s.TotalBeds > 0)
            .ToList();
        var hospitalQueryIbges = regionCandidateSnapshots.Select(s => s.Ibge6).Append(target.Ibge6).Distinct().ToArray();

        var hospitalsTask = _repository.GetHospitalsForMunicipalitiesAsync(hospitalQueryIbges, effectiveBedType, effectiveMonth, ct);
        var historyTask = _repository.GetAdmissionHistoryForForecastAsync([target.Ibge6], effectiveMonth, observedStartMonth, ct);
        var relationsTask = _repository.GetReceiverRelationsAsync(
            target.Ibge6,
            regionCandidateSnapshots.Select(s => s.Ibge6).ToArray(),
            effectiveMonth,
            flowStartMonth,
            ct);

        await Task.WhenAll(hospitalsTask, historyTask, relationsTask);

        var (occupiedBeds, hasAdjustment) = HealthRepository.ComputeEffectiveOccupied(
            target.TotalBeds, target.NonIcuTotalBeds, target.PatientDays, target.IcuDays,
            target.ApprovedOutgoingBeds, target.ApprovedIncomingBeds, effectiveBedType, daysInMonth);

        var currentIndicator = OccupancyCalculator.BuildIndicator(
            effectiveBedType, occupiedBeds, target.TotalBeds, source: "CNES + SIH/SUS", simulated: hasAdjustment);

        var targetHistory = historyTask.Result;
        var (historicalSameMonthAvg, recentTrendRatio) = ComputeHistoricalAndTrend(
            targetHistory, effectiveMonth, target.Admissions);

        var forecast = OccupancyCalculator.ForecastNext7Days(
            bedType: effectiveBedType,
            totalBeds: target.TotalBeds,
            currentOccupiedBeds: occupiedBeds,
            currentMonthAdmissions: target.Admissions,
            historicalSameMonthAvgAdmissions: historicalSameMonthAvg,
            recentTrendRatio: recentTrendRatio,
            daysInMonth: daysInMonth,
            calculatedAt: calculatedAt);

        var observedSeries = BuildObservedSeries(observedStartMonth, effectiveMonth, targetHistory);
        var projectedSeries = BuildProjectedSeries(forecast.ForecastAdmissions7d, recentTrendRatio);
        var exceedsCritical = OccupancyCalculator.ShouldTriggerAlert(currentIndicator, forecast.ForecastIndicator);

        var hospitalsByIbge = hospitalsTask.Result
            .GroupBy(h => h.Ibge6, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var primaryHospital = hospitalsByIbge.GetValueOrDefault(target.Ibge6)?.FirstOrDefault();

        var receiverCandidates = regionCandidateSnapshots.Select(cand =>
        {
            var (candOcc, candAdj) = HealthRepository.ComputeEffectiveOccupied(
                cand.TotalBeds, cand.NonIcuTotalBeds, cand.PatientDays, cand.IcuDays,
                cand.ApprovedOutgoingBeds, cand.ApprovedIncomingBeds, effectiveBedType, daysInMonth);
            var candIndicator = OccupancyCalculator.BuildIndicator(
                effectiveBedType, candOcc, cand.TotalBeds, source: "CNES + SIH/SUS", simulated: candAdj);
            var rel = relationsTask.Result.GetValueOrDefault(cand.Ibge6);
            var dist = rel?.DistanceKm ?? OccupancyCalculator.CalculateHaversineKm(
                target.Latitude, target.Longitude, cand.Latitude, cand.Longitude);
            var flow = rel is null
                ? 0
                : rel.CurrentMonthFlow > 0
                    ? rel.CurrentMonthFlow
                    : (int)Math.Round(rel.RecentAvgFlow, MidpointRounding.AwayFromZero);
            var candHosp = hospitalsByIbge.GetValueOrDefault(cand.Ibge6)?.FirstOrDefault();

            return new ReceiverCandidate(
                cand.Ibge6,
                cand.Ibge6,
                cand.Name,
                cand.HealthRegionCode,
                candHosp?.Cnes,
                candHosp?.HospitalName,
                dist,
                flow,
                candIndicator);
        });

        var receivers = OccupancyCalculator.SelectReceivers(
            target.Ibge6, target.HealthRegionCode, effectiveBedType, receiverCandidates);

        var earlyWarningMessage = exceedsCritical
            ? string.Format(
                PtBr,
                "Sinal crítico em {0}: ocupação atual de {1:0.0}% e projeção de {2:0.0}% para os próximos 7 dias ({3} internações previstas), acima do limite seguro de 85,0%.",
                target.Name,
                currentIndicator.OccupancyRate,
                forecast.ForecastIndicator.OccupancyRate,
                forecast.ForecastAdmissions7d)
            : currentIndicator.Status == OccupancyStatuses.Attention || forecast.ForecastIndicator.Status == OccupancyStatuses.Attention
                ? string.Format(
                    PtBr,
                    "{0} está em faixa de atenção ({1:0.0}% atual e {2:0.0}% projetada em 7 dias). Acompanhe a evolução semanal.",
                    target.Name,
                    currentIndicator.OccupancyRate,
                    forecast.ForecastIndicator.OccupancyRate)
                : string.Format(
                    PtBr,
                    "{0} opera em faixa normal ({1:0.0}% atual e {2:0.0}% projetada em 7 dias), com folga operacional preservada.",
                    target.Name,
                    currentIndicator.OccupancyRate,
                    forecast.ForecastIndicator.OccupancyRate);

        var operationalOpportunity = receivers.Count > 0
            ? string.Format(
                PtBr,
                "Receptores aptos na região {0}: {1}.",
                region.Name,
                string.Join("; ", receivers.Select(r => string.Format(
                    PtBr,
                    "{0} ({1:0.0} km, ocupação {2:0.0}%, folga segura de até {3} leito(s))",
                    r.MunicipalityName,
                    r.DistanceKm,
                    r.CurrentIndicator.OccupancyRate,
                    r.SafeReceptionCapacity))))
            : $"Nenhum município receptor em faixa Normal encontrado na região {region.Name} para este tipo de leito.";

        return new MunicipalityForecastResponse(
            MunicipalityId: target.Ibge6,
            MunicipalityName: target.Name,
            HospitalCnes: primaryHospital?.Cnes,
            HospitalName: primaryHospital?.HospitalName,
            HealthRegionId: target.HealthRegionCode,
            HealthRegionName: target.HealthRegionName,
            BedType: effectiveBedType,
            ReferenceMonth: effectiveMonth,
            CalculatedAt: calculatedAt,
            CurrentMonthAdmissions: target.Admissions,
            ForecastAdmissions7d: forecast.ForecastAdmissions7d,
            TrendPercent: forecast.TrendPercent,
            CurrentIndicator: currentIndicator,
            Forecast7dIndicator: forecast.ForecastIndicator,
            ObservedSeries: observedSeries,
            ProjectedSeries: projectedSeries,
            ExceedsCriticalLimit: exceedsCritical,
            EarlyWarningMessage: earlyWarningMessage,
            OperationalOpportunityMessage: operationalOpportunity,
            Source: "SIH/SUS + CNES",
            Simulated: true);
    }

    public async Task<MunicipalityDetailResponse> GetMunicipalityDetailAsync(
        string municipalityId,
        string? bedType = null,
        string? month = null,
        CancellationToken ct = default)
    {
        var trimmedMun = (municipalityId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedMun))
            throw new BusinessRuleException("O código IBGE do município é obrigatório.");

        var effectiveBedType = OccupancyCalculator.NormalizeBedType(bedType, DefaultBedType);
        var effectiveMonth = OccupancyCalculator.NormalizeReferenceMonth(month, DefaultMonth);
        var daysInMonth = OccupancyCalculator.GetDaysInReferenceMonth(effectiveMonth);
        var calculatedAt = DateTime.UtcNow;

        var icuTask = _repository.GetMunicipalitySnapshotAsync(trimmedMun, BedTypes.AdultIcu, effectiveMonth, ct);
        var clinicalTask = _repository.GetMunicipalitySnapshotAsync(trimmedMun, BedTypes.Clinical, effectiveMonth, ct);
        await Task.WhenAll(icuTask, clinicalTask);

        var icuSnap = icuTask.Result
            ?? throw new NotFoundException($"Município '{trimmedMun}' não encontrado.");
        var clinicalSnap = clinicalTask.Result ?? icuSnap;

        var selectedSnap = effectiveBedType == BedTypes.AdultIcu ? icuSnap : clinicalSnap;
        var recentStartMonth = AddMonths(effectiveMonth, -5);

        var hospitalsTask = _repository.GetHospitalsForMunicipalitiesAsync([trimmedMun], effectiveBedType, effectiveMonth, ct);
        var historyTask = _repository.GetAdmissionHistoryForForecastAsync([trimmedMun], effectiveMonth, recentStartMonth, ct);
        var demandTask = _repository.GetDemandCompositionAsync(trimmedMun, effectiveMonth, ct);
        var flowsTask = _repository.GetMunicipalityFlowsAsync(trimmedMun, effectiveMonth, ct);

        await Task.WhenAll(hospitalsTask, historyTask, demandTask, flowsTask);

        var (icuOcc, icuAdj) = HealthRepository.ComputeEffectiveOccupied(
            icuSnap.TotalBeds, icuSnap.NonIcuTotalBeds, icuSnap.PatientDays, icuSnap.IcuDays,
            icuSnap.ApprovedOutgoingBeds, icuSnap.ApprovedIncomingBeds, BedTypes.AdultIcu, daysInMonth);
        var adultIcuIndicator = OccupancyCalculator.BuildIndicator(
            BedTypes.AdultIcu, icuOcc, icuSnap.TotalBeds, source: "CNES + SIH/SUS", simulated: icuAdj);

        var (clinOcc, clinAdj) = HealthRepository.ComputeEffectiveOccupied(
            clinicalSnap.TotalBeds, clinicalSnap.NonIcuTotalBeds, clinicalSnap.PatientDays, clinicalSnap.IcuDays,
            clinicalSnap.ApprovedOutgoingBeds, clinicalSnap.ApprovedIncomingBeds, BedTypes.Clinical, daysInMonth);
        var clinicalIndicator = OccupancyCalculator.BuildIndicator(
            BedTypes.Clinical, clinOcc, clinicalSnap.TotalBeds, source: "CNES + SIH/SUS", simulated: clinAdj);

        var selectedIndicator = effectiveBedType == BedTypes.AdultIcu ? adultIcuIndicator : clinicalIndicator;
        var selectedAdj = effectiveBedType == BedTypes.AdultIcu ? icuAdj : clinAdj;

        var (historicalSameMonthAvg, recentTrendRatio) = ComputeHistoricalAndTrend(
            historyTask.Result, effectiveMonth, selectedSnap.Admissions);

        var forecast = OccupancyCalculator.ForecastNext7Days(
            bedType: effectiveBedType,
            totalBeds: selectedIndicator.TotalBeds,
            currentOccupiedBeds: selectedIndicator.OccupiedBeds,
            currentMonthAdmissions: selectedSnap.Admissions,
            historicalSameMonthAvgAdmissions: historicalSameMonthAvg,
            recentTrendRatio: recentTrendRatio,
            daysInMonth: daysInMonth,
            calculatedAt: calculatedAt);

        var hospitalDtos = BuildHospitalSummaries(
            hospitalsTask.Result, effectiveBedType, selectedIndicator.OccupiedBeds, selectedAdj);
        var primaryHospital = hospitalDtos.FirstOrDefault();

        var municipalityDto = new MunicipalityDto(
            MunicipalityId: selectedSnap.Ibge6,
            IbgeCode: selectedSnap.Ibge6,
            Ibge7Code: selectedSnap.Ibge7,
            Name: selectedSnap.Name,
            HealthRegionId: selectedSnap.HealthRegionCode,
            HealthRegionName: selectedSnap.HealthRegionName,
            MacroRegionName: selectedSnap.MacroRegionName,
            Latitude: selectedSnap.Latitude,
            Longitude: selectedSnap.Longitude,
            HospitalCnes: primaryHospital?.Cnes,
            HospitalName: primaryHospital?.Name,
            Hospitals: hospitalDtos,
            CurrentIndicator: selectedIndicator,
            Forecast7dIndicator: forecast.ForecastIndicator,
            TrendPercent: forecast.TrendPercent,
            Population: selectedSnap.Population,
            MonthlyAdmissions: selectedSnap.Admissions,
            Source: "CNES + SIH/SUS + IBGE",
            Simulated: selectedAdj);

        var totalChapterAdmissions = demandTask.Result.Sum(d => d.Admissions);
        var demandComposition = demandTask.Result
            .Take(8)
            .Select(d => new DemandCompositionItemDto(
                Chapter: d.Chapter,
                Description: d.Description,
                Admissions: d.Admissions,
                SharePercent: totalChapterAdmissions > 0
                    ? Math.Round(d.Admissions * 100.0 / totalChapterAdmissions, 1, MidpointRounding.AwayFromZero)
                    : 0.0))
            .ToList();

        var (inboundFlow, outboundFlow) = flowsTask.Result;

        return new MunicipalityDetailResponse(
            Municipality: municipalityDto,
            AdultIcuIndicator: adultIcuIndicator,
            ClinicalIndicator: clinicalIndicator,
            DemandComposition: demandComposition,
            InboundFlowMonth: inboundFlow,
            OutboundFlowMonth: outboundFlow,
            ForecastAdmissions7d: forecast.ForecastAdmissions7d,
            CalculatedAt: calculatedAt,
            Source: "CNES + SIH/SUS + IBGE",
            Simulated: icuAdj || clinAdj);
    }

    // ========================================================================
    // Internal Pure Helpers
    // ========================================================================

    internal static (double HistoricalSameMonthAvg, double RecentTrendRatio) ComputeHistoricalAndTrend(
        IReadOnlyList<MonthlyAdmissionPointRow> history,
        string referenceMonth,
        int currentMonthAdmissions)
    {
        var monthSuffix = referenceMonth[4..7]; // "-MM"
        var priorSameMonth = history
            .Where(h => h.ReferenceMonth.EndsWith(monthSuffix, StringComparison.Ordinal)
                        && string.CompareOrdinal(h.ReferenceMonth, referenceMonth) < 0
                        && h.Admissions > 0)
            .OrderByDescending(h => h.ReferenceMonth, StringComparer.Ordinal)
            .Take(3)
            .ToList();

        var historicalSameMonthAvg = priorSameMonth.Count > 0
            ? priorSameMonth.Average(h => (double)h.Admissions)
            : Math.Max(0, currentMonthAdmissions);

        var byMonth = history
            .GroupBy(h => h.ReferenceMonth, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Admissions), StringComparer.Ordinal);

        var m0 = referenceMonth;
        var m1 = AddMonths(m0, -1);
        var m2 = AddMonths(m0, -2);
        var m3 = AddMonths(m0, -3);

        var v0 = byMonth.TryGetValue(m0, out var a0) ? a0 : currentMonthAdmissions;
        var has1 = byMonth.TryGetValue(m1, out var v1) && v1 > 0;
        var has2 = byMonth.TryGetValue(m2, out var v2) && v2 > 0;
        var has3 = byMonth.TryGetValue(m3, out var v3) && v3 > 0;

        double rawRatio;
        if (v0 > 0 && has1 && has2 && has3)
        {
            rawRatio = ((v0 + v1) / 2.0) / ((v2 + v3) / 2.0);
        }
        else if (v0 > 0 && (has1 || has2))
        {
            var priorSum = (has1 ? v1 : 0) + (has2 ? v2 : 0);
            var priorCount = (has1 ? 1 : 0) + (has2 ? 1 : 0);
            rawRatio = v0 / (priorSum / (double)priorCount);
        }
        else
        {
            rawRatio = 1.0;
        }

        return (historicalSameMonthAvg, Math.Clamp(rawRatio, 0.70, 1.40));
    }

    internal static IReadOnlyList<HospitalSummaryDto> BuildHospitalSummaries(
        IReadOnlyList<HospitalBedRow> hospitals,
        string bedType,
        int municipalityOccupiedBeds,
        bool simulated)
    {
        if (hospitals.Count == 0)
            return [];

        var totalBeds = hospitals.Sum(h => h.SusBeds);
        if (totalBeds <= 0)
        {
            return hospitals
                .Select(h => new HospitalSummaryDto(
                    h.Cnes,
                    h.HospitalName,
                    OccupancyCalculator.BuildIndicator(bedType, 0, h.SusBeds, simulated: simulated)))
                .ToList();
        }

        // Largest-remainder proportional apportionment keeps hospital totals aligned with municipality totals
        var targetOccupied = Math.Clamp(municipalityOccupiedBeds, 0, totalBeds);
        var quotas = hospitals
            .Select((h, idx) =>
            {
                var exact = targetOccupied * (h.SusBeds / (double)totalBeds);
                var floor = Math.Min(h.SusBeds, (int)Math.Floor(exact));
                return (Index: idx, Hospital: h, Floor: floor, Fraction: exact - floor);
            })
            .ToArray();

        var allocated = quotas.Select(q => q.Floor).ToArray();
        var remainder = targetOccupied - allocated.Sum();

        foreach (var item in quotas.OrderByDescending(q => q.Fraction).ThenBy(q => q.Index))
        {
            if (remainder <= 0)
                break;

            if (allocated[item.Index] < item.Hospital.SusBeds)
            {
                allocated[item.Index]++;
                remainder--;
            }
        }

        var result = new List<HospitalSummaryDto>(hospitals.Count);
        for (var i = 0; i < hospitals.Count; i++)
        {
            var h = hospitals[i];
            result.Add(new HospitalSummaryDto(
                Cnes: h.Cnes,
                Name: h.HospitalName,
                CurrentIndicator: OccupancyCalculator.BuildIndicator(
                    bedType, allocated[i], h.SusBeds, source: "CNES + SIH/SUS", simulated: simulated)));
        }

        return result;
    }

    private static string BuildAlertReason(BedOccupancyIndicatorDto current, Forecast7dResult forecast)
    {
        var currentCritical = current.OccupancyRate > OccupancyCalculator.CriticalThreshold;
        var forecastCritical = forecast.ForecastIndicator.OccupancyRate > OccupancyCalculator.CriticalThreshold;

        if (currentCritical && forecastCritical)
        {
            return string.Format(
                PtBr,
                "Ocupação atual de {0:0.0}% e previsão de 7 dias em {1:0.0}%, acima do limite crítico de 85,0%.",
                current.OccupancyRate,
                forecast.ForecastIndicator.OccupancyRate);
        }

        if (currentCritical)
        {
            return string.Format(
                PtBr,
                "Ocupação atual de {0:0.0}% acima do limite crítico de 85,0%.",
                current.OccupancyRate);
        }

        return string.Format(
            PtBr,
            "Previsão para 7 dias atinge {0:0.0}% (tendência de {1:+0.0;-0.0;0.0}%), acima do limite crítico de 85,0%.",
            forecast.ForecastIndicator.OccupancyRate,
            forecast.TrendPercent);
    }

    private static List<CapacitySeriesPointDto> BuildCapacitySeries(
        string startMonth,
        string endMonth,
        string bedType,
        IReadOnlyList<MonthlyBedPointRow> bedRows,
        IReadOnlyList<MonthlyAdmissionPointRow> admissionRows,
        int currentMonthBeds,
        int currentMonthOccupied,
        int currentMonthAdmissions)
    {
        var bedsByMonth = bedRows
            .GroupBy(b => b.ReferenceMonth, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        var admissionsByMonth = admissionRows
            .Where(a => string.CompareOrdinal(a.ReferenceMonth, startMonth) >= 0
                        && string.CompareOrdinal(a.ReferenceMonth, endMonth) <= 0)
            .GroupBy(a => a.ReferenceMonth, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        var points = new List<CapacitySeriesPointDto>();
        foreach (var ym in EnumerateMonths(startMonth, endMonth))
        {
            if (string.Equals(ym, endMonth, StringComparison.Ordinal))
            {
                var rate = OccupancyCalculator.BuildIndicator(bedType, currentMonthOccupied, currentMonthBeds).OccupancyRate;
                points.Add(new CapacitySeriesPointDto(
                    Month: ym,
                    Label: FormatMonthLabel(ym),
                    AdmissionDemand: currentMonthAdmissions,
                    SusBeds: currentMonthBeds,
                    OccupancyRate: rate));
                continue;
            }

            var monthBeds = bedsByMonth.GetValueOrDefault(ym, []);
            var monthAdmissions = admissionsByMonth.GetValueOrDefault(ym, []);
            var totalBeds = monthBeds.Sum(b => b.TotalBeds);
            var totalAdm = monthAdmissions.Sum(a => a.Admissions);

            if (totalBeds == 0 && totalAdm == 0)
                continue;

            var admByIbge = monthAdmissions.ToDictionary(a => a.Ibge6, StringComparer.OrdinalIgnoreCase);
            var days = OccupancyCalculator.GetDaysInReferenceMonth(ym);
            var totalOccupied = 0;

            foreach (var b in monthBeds.Where(x => x.TotalBeds > 0))
            {
                admByIbge.TryGetValue(b.Ibge6, out var adm);
                var (occ, _) = HealthRepository.ComputeEffectiveOccupied(
                    b.TotalBeds,
                    b.NonIcuTotalBeds,
                    adm?.PatientDays ?? 0,
                    adm?.IcuDays ?? 0,
                    approvedOutgoingBeds: 0,
                    approvedIncomingBeds: 0,
                    bedType,
                    days);
                totalOccupied += occ;
            }

            var ratePrev = OccupancyCalculator.BuildIndicator(bedType, totalOccupied, totalBeds).OccupancyRate;
            points.Add(new CapacitySeriesPointDto(
                Month: ym,
                Label: FormatMonthLabel(ym),
                AdmissionDemand: totalAdm,
                SusBeds: totalBeds,
                OccupancyRate: ratePrev));
        }

        return points;
    }

    private static List<MacroTerritoryStatusDto> BuildMacroTerritories(
        IReadOnlyList<MacroMunicipalityOccupancyRow> macroRows,
        string bedType,
        int daysInMonth)
    {
        var totalsByMacro = new Dictionary<string, (int Beds, int Occupied)>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in macroRows)
        {
            var (occ, _) = HealthRepository.ComputeEffectiveOccupied(
                row.TotalBeds, row.NonIcuTotalBeds, row.PatientDays, row.IcuDays,
                row.ApprovedOutgoingBeds, row.ApprovedIncomingBeds, bedType, daysInMonth);

            totalsByMacro.TryGetValue(row.MacroRegionCode, out var current);
            totalsByMacro[row.MacroRegionCode] = (current.Beds + row.TotalBeds, current.Occupied + occ);
        }

        var result = new List<MacroTerritoryStatusDto>(MacroHubs.Length);
        foreach (var hub in MacroHubs)
        {
            var hubBeds = 0;
            var hubOccupied = 0;
            foreach (var code in hub.MacroRegionCodes)
            {
                if (totalsByMacro.TryGetValue(code, out var agg))
                {
                    hubBeds += agg.Beds;
                    hubOccupied += agg.Occupied;
                }
            }

            var indicator = OccupancyCalculator.BuildIndicator(bedType, hubOccupied, hubBeds);
            result.Add(new MacroTerritoryStatusDto(
                Hub: hub.Hub,
                MacroRegion: hub.MacroRegionLabel,
                OccupancyRate: indicator.OccupancyRate,
                Status: indicator.Status,
                TotalBeds: indicator.TotalBeds,
                OccupiedBeds: indicator.OccupiedBeds,
                PrimaryRegionId: hub.PrimaryRegionId));
        }

        return result;
    }

    private static List<ForecastPointDto> BuildObservedSeries(
        string startMonth,
        string endMonth,
        IReadOnlyList<MonthlyAdmissionPointRow> history)
    {
        var byMonth = history
            .Where(h => string.CompareOrdinal(h.ReferenceMonth, startMonth) >= 0
                        && string.CompareOrdinal(h.ReferenceMonth, endMonth) <= 0)
            .GroupBy(h => h.ReferenceMonth, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Admissions), StringComparer.Ordinal);

        var points = new List<ForecastPointDto>();
        foreach (var ym in EnumerateMonths(startMonth, endMonth))
        {
            if (!byMonth.TryGetValue(ym, out var admissions))
                continue;

            var days = OccupancyCalculator.GetDaysInReferenceMonth(ym);
            var weeklyRate = Math.Round(admissions * 7.0 / days, 1, MidpointRounding.AwayFromZero);
            points.Add(new ForecastPointDto(
                Label: FormatMonthLabel(ym),
                Value: weeklyRate,
                Min: weeklyRate,
                Max: weeklyRate,
                Projected: false));
        }

        return points;
    }

    private static List<ForecastPointDto> BuildProjectedSeries(int forecastAdmissions7d, double recentTrendRatio)
    {
        var weeklyStepFactor = Math.Clamp(1.0 + ((recentTrendRatio - 1.0) * 0.25), 0.92, 1.10);
        var points = new List<ForecastPointDto>(4);

        for (var week = 1; week <= 4; week++)
        {
            var value = Math.Round(
                forecastAdmissions7d * Math.Pow(weeklyStepFactor, week - 1),
                1,
                MidpointRounding.AwayFromZero);
            var spread = 0.08 + ((week - 1) * 0.04);
            var min = Math.Max(0.0, Math.Round(value * (1.0 - spread), 1, MidpointRounding.AwayFromZero));
            var max = Math.Round(value * (1.0 + spread), 1, MidpointRounding.AwayFromZero);

            points.Add(new ForecastPointDto(
                Label: $"+{week * 7}d",
                Value: value,
                Min: min,
                Max: max,
                Projected: true));
        }

        return points;
    }

    internal static string AddMonths(string referenceMonth, int deltaMonths)
    {
        var year = int.Parse(referenceMonth[..4], CultureInfo.InvariantCulture);
        var month = int.Parse(referenceMonth[5..7], CultureInfo.InvariantCulture);
        var shifted = new DateOnly(year, month, 1).AddMonths(deltaMonths);
        return $"{shifted.Year:D4}-{shifted.Month:D2}";
    }

    private static IEnumerable<string> EnumerateMonths(string startMonth, string endMonth)
    {
        var current = startMonth;
        while (string.CompareOrdinal(current, endMonth) <= 0)
        {
            yield return current;
            current = AddMonths(current, 1);
        }
    }

    private static string FormatMonthLabel(string referenceMonth)
    {
        var yearShort = referenceMonth[2..4];
        var monthIndex = int.Parse(referenceMonth[5..7], CultureInfo.InvariantCulture) - 1;
        return $"{MonthAbbreviationsPtBr[monthIndex]}/{yearShort}";
    }
}
