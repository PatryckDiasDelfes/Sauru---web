using System.Globalization;
using Sauru.Api.Contracts;
using Sauru.Api.Data;
using Sauru.Api.Infra;

namespace Sauru.Api.Services;

public interface ISimulationService
{
    Task<IReadOnlyList<ReceiverMunicipalityDto>> GetReceiversAsync(
        string originMunicipalityId,
        string? bedType = null,
        string? month = null,
        CancellationToken ct = default);

    Task<TransferSimulationResponse> SimulateTransferAsync(
        TransferSimulationRequest request,
        CancellationToken ct = default);

    Task<TransferDecisionRecordDto> RecordDecisionAsync(
        TransferDecisionRequest request,
        long managerUserId,
        CancellationToken ct = default);

    Task<IReadOnlyList<TransferDecisionRecordDto>> GetDecisionsAsync(
        string? regionId = null,
        CancellationToken ct = default);

    Task<DemoResetResponse> ResetDemoAsync(CancellationToken ct = default);
}

public class SimulationService(
    HealthRepository repository,
    IConfiguration configuration) : ISimulationService
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private readonly HealthRepository _repository = repository;
    private readonly IConfiguration _configuration = configuration;

    private string DefaultBedType => _configuration["Sauru:DefaultBedType"] ?? BedTypes.AdultIcu;
    private string DefaultMonth => _configuration["Sauru:DefaultMonth"] ?? "2026-06";

    private const string SimulationSource = "Simulação SAURU (CNES + SIH/SUS)";

    public async Task<IReadOnlyList<ReceiverMunicipalityDto>> GetReceiversAsync(
        string originMunicipalityId,
        string? bedType = null,
        string? month = null,
        CancellationToken ct = default)
    {
        var trimmedOrigin = (originMunicipalityId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedOrigin))
            throw new BusinessRuleException("O código IBGE do município de origem é obrigatório.");

        var effectiveBedType = OccupancyCalculator.NormalizeBedType(bedType, DefaultBedType);
        var effectiveMonth = OccupancyCalculator.NormalizeReferenceMonth(month, DefaultMonth);

        var origin = await _repository.GetMunicipalitySnapshotAsync(trimmedOrigin, effectiveBedType, effectiveMonth, ct)
            ?? throw new NotFoundException($"Município de origem '{trimmedOrigin}' não encontrado.");

        var regionSnapshots = await _repository.GetRegionMunicipalitySnapshotsAsync(
            origin.HealthRegionCode, effectiveBedType, effectiveMonth, ct);
        var projections = await _repository.GetBedDayForecastsAsync(
            regionSnapshots.Select(row => row.Ibge6).ToArray(), effectiveBedType, effectiveMonth, ct);

        return await BuildReceiverSuggestionsAsync(
            _repository, origin, regionSnapshots, projections, effectiveBedType, effectiveMonth, ct);
    }

    internal static async Task<IReadOnlyList<ReceiverMunicipalityDto>> BuildReceiverSuggestionsAsync(
        HealthRepository repository,
        MunicipalitySnapshotRow origin,
        IReadOnlyList<MunicipalitySnapshotRow> regionSnapshots,
        IReadOnlyDictionary<string, BedDayForecastDto> projections,
        string bedType,
        string referenceMonth,
        CancellationToken ct)
    {
        if (!projections.ContainsKey(origin.Ibge6)) return [];

        var candidateRows = regionSnapshots
            .Where(row => row.Ibge6 != origin.Ibge6 && projections.ContainsKey(row.Ibge6))
            .ToList();
        if (candidateRows.Count == 0) return [];

        var candidateIbges = candidateRows.Select(row => row.Ibge6).ToArray();
        var flowWindowStart = ForecastService.AddMonths(referenceMonth, -2);
        var hospitalsTask = repository.GetHospitalsForMunicipalitiesAsync(candidateIbges, bedType, referenceMonth, ct);
        var relationsTask = repository.GetReceiverRelationsAsync(
            origin.Ibge6, candidateIbges, referenceMonth, flowWindowStart, ct);
        await Task.WhenAll(hospitalsTask, relationsTask);

        var primaryHospitalByIbge = hospitalsTask.Result
            .GroupBy(h => h.Ibge6, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var daysInMonth = OccupancyCalculator.GetDaysInReferenceMonth(referenceMonth);

        var candidates = candidateRows.Select(row =>
        {
            var relation = relationsTask.Result.GetValueOrDefault(row.Ibge6);
            var distanceKm = relation?.DistanceKm ?? OccupancyCalculator.CalculateHaversineKm(
                origin.Latitude, origin.Longitude, row.Latitude, row.Longitude);
            var hospital = primaryHospitalByIbge.GetValueOrDefault(row.Ibge6);
            return new ReceiverCandidate(
                MunicipalityId: row.Ibge6,
                IbgeCode: row.Ibge6,
                MunicipalityName: row.Name,
                HealthRegionId: row.HealthRegionCode,
                HospitalCnes: hospital?.Cnes,
                HospitalName: hospital?.HospitalName,
                DistanceKm: distanceKm,
                HistoricalMonthlyFlow: relation?.RecentAvgFlow ?? 0,
                CurrentIndicator: row.BuildOccupancyIndicator(bedType, daysInMonth),
                ProjectedDemand: projections[row.Ibge6],
                HasFlowHistory: relation?.HasFlowHistory == true);
        });

        return OccupancyCalculator.SelectReceivers(origin.Ibge6, origin.HealthRegionCode, bedType, candidates);
    }

    public async Task<TransferSimulationResponse> SimulateTransferAsync(
        TransferSimulationRequest request,
        CancellationToken ct = default)
    {
        var originId = (request.OriginId ?? string.Empty).Trim();
        var destinationId = (request.DestinationId ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(originId) || string.IsNullOrWhiteSpace(destinationId))
            throw new BusinessRuleException("Os códigos IBGE de origem e destino são obrigatórios.");

        var effectiveBedType = OccupancyCalculator.NormalizeBedType(request.BedType, DefaultBedType);
        var effectiveMonth = OccupancyCalculator.NormalizeReferenceMonth(request.ReferenceMonth, DefaultMonth);
        var daysInMonth = OccupancyCalculator.GetDaysInReferenceMonth(effectiveMonth);

        var originTask = _repository.GetMunicipalitySnapshotAsync(originId, effectiveBedType, effectiveMonth, ct);
        var destinationTask = _repository.GetMunicipalitySnapshotAsync(destinationId, effectiveBedType, effectiveMonth, ct);
        var distanceTask = _repository.GetDistanceKmAsync(originId, destinationId, ct);
        var projectionsTask = _repository.GetBedDayForecastsAsync(
            [originId, destinationId], effectiveBedType, effectiveMonth, ct);
        await Task.WhenAll(originTask, destinationTask, distanceTask, projectionsTask);

        var origin = originTask.Result
            ?? throw new NotFoundException($"Município de origem '{originId}' não encontrado.");
        var destination = destinationTask.Result
            ?? throw new NotFoundException($"Município de destino '{destinationId}' não encontrado.");

        HealthRepository.EnsureSameHealthRegion(origin, destination);

        var sameCity = origin.Ibge6 == destination.Ibge6;
        var distanceKm = sameCity
            ? 0.0
            : Math.Round(distanceTask.Result ?? OccupancyCalculator.CalculateHaversineKm(
                origin.Latitude, origin.Longitude, destination.Latitude, destination.Longitude),
                1, MidpointRounding.AwayFromZero);
        var evaluation = sameCity
            ? new ProjectedTransferEvaluation(false, "Origem e destino devem ser municípios distintos.", null)
            : OccupancyCalculator.EvaluateProjectedTransfer(
                projectionsTask.Result.GetValueOrDefault(origin.Ibge6),
                projectionsTask.Result.GetValueOrDefault(destination.Ibge6),
                request.BedCount);

        var originBefore = origin.BuildOccupancyIndicator(effectiveBedType, daysInMonth);
        var destinationBefore = destination.BuildOccupancyIndicator(effectiveBedType, daysInMonth);
        var referenceEvaluation = evaluation.Window is not null
            ? OccupancyCalculator.EvaluateTransfer(originBefore, destinationBefore, request.BedCount)
            : null;

        var window = evaluation.Window;
        var rationale = evaluation.Feasible && window is not null
            ? string.Format(PtBr,
                "Na janela de {0:dd/MM/yyyy} a {1:dd/MM/yyyy}, o remanejamento de {2} leitos-dia altera a pressão da origem de {3:0.0}% para {4:0.0}% e a do destino de {5:0.0}% para {6:0.0}%.",
                window.OriginBefore.WindowStart, window.OriginBefore.WindowEnd, window.TransferredBedDays,
                window.OriginBefore.PressurePercent, window.OriginAfter.PressurePercent,
                window.DestinationBefore.PressurePercent, window.DestinationAfter.PressurePercent)
            : evaluation.BlockReason!;

        return new TransferSimulationResponse(
            Feasible: evaluation.Feasible,
            BlockReason: evaluation.BlockReason,
            OriginId: origin.Ibge6,
            OriginName: origin.Name,
            DestinationId: destination.Ibge6,
            DestinationName: destination.Name,
            BedType: effectiveBedType,
            ReferenceMonth: effectiveMonth,
            BedCount: request.BedCount,
            DistanceKm: distanceKm,
            OriginBefore: originBefore,
            OriginAfter: referenceEvaluation?.OriginAfter ?? originBefore with { Source = SimulationSource, Simulated = true },
            DestinationBefore: destinationBefore,
            DestinationAfter: referenceEvaluation?.DestinationAfter ?? destinationBefore with { Source = SimulationSource, Simulated = true },
            Rationale: rationale,
            Source: SimulationSource,
            Simulated: true,
            ProjectedWindow: window) { UsesProjectedWindow = true };
    }

    public async Task<TransferDecisionRecordDto> RecordDecisionAsync(
        TransferDecisionRequest request,
        long managerUserId,
        CancellationToken ct = default)
    {
        var originId = (request.OriginId ?? string.Empty).Trim();
        var destinationId = (request.DestinationId ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(originId) || string.IsNullOrWhiteSpace(destinationId))
            throw new BusinessRuleException("Os códigos IBGE de origem e destino são obrigatórios.");

        if (string.Equals(originId, destinationId, StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Origem e destino devem ser municípios distintos.");

        if (request.BedCount <= 0)
            throw new BusinessRuleException("A quantidade de leitos a transferir deve ser maior que zero.");

        var normalizedStatus = NormalizeDecisionStatus(request.Decision);
        var effectiveBedType = OccupancyCalculator.NormalizeBedType(request.BedType, DefaultBedType);
        var effectiveMonth = OccupancyCalculator.NormalizeReferenceMonth(request.ReferenceMonth, DefaultMonth);

        return await _repository.RecordTransferDecisionAsync(
            new DecisionInsertParams(
                HealthRegionCode: string.Empty,
                ReferenceMonth: effectiveMonth,
                BedType: effectiveBedType,
                OriginIbge6: originId,
                DestinationIbge6: destinationId,
                BedCount: request.BedCount,
                NormalizedStatus: normalizedStatus,
                ManagerUserId: managerUserId,
                Note: request.Note),
            ct);
    }

    public async Task<IReadOnlyList<TransferDecisionRecordDto>> GetDecisionsAsync(
        string? regionId = null,
        CancellationToken ct = default) =>
        await _repository.GetRecentDecisionsAsync(regionId, limit: 50, ct);

    public async Task<DemoResetResponse> ResetDemoAsync(CancellationToken ct = default)
    {
        var removed = await _repository.ResetDemoDecisionsAsync(ct);
        return new DemoResetResponse(
            Reset: true,
            RemovedDecisions: removed,
            Message: $"Cenário demonstrativo restaurado com sucesso. {removed} decisão(ões) removida(s).");
    }

    private static string NormalizeDecisionStatus(string? decision)
    {
        var normalized = (decision ?? string.Empty).Trim().ToLowerInvariant();
        return normalized switch
        {
            "approved" or "aprovado" or "aprovada" or "aprovar" => "approved",
            "rejected" or "recusado" or "recusada" or "recusar" => "rejected",
            _ => throw new BusinessRuleException(
                $"Decisão inválida: '{decision}'. Informe 'approved' (aprovar) ou 'rejected' (recusar).")
        };
    }
}
