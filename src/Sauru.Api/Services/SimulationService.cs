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
        var daysInMonth = OccupancyCalculator.GetDaysInReferenceMonth(effectiveMonth);

        var origin = await _repository.GetMunicipalitySnapshotAsync(trimmedOrigin, effectiveBedType, effectiveMonth, ct)
            ?? throw new NotFoundException($"Município de origem '{trimmedOrigin}' não encontrado.");

        var regionSnapshots = await _repository.GetRegionMunicipalitySnapshotsAsync(
            origin.HealthRegionCode, effectiveBedType, effectiveMonth, ct);

        var candidatesRows = regionSnapshots
            .Where(s => !string.Equals(s.Ibge6, origin.Ibge6, StringComparison.OrdinalIgnoreCase) && s.TotalBeds > 0)
            .ToList();

        if (candidatesRows.Count == 0)
            return [];

        var candidateIbges = candidatesRows.Select(c => c.Ibge6).ToArray();
        var flowWindowStart = ForecastService.AddMonths(effectiveMonth, -2);

        var hospitalsTask = _repository.GetHospitalsForMunicipalitiesAsync(candidateIbges, effectiveBedType, effectiveMonth, ct);
        var relationsTask = _repository.GetReceiverRelationsAsync(origin.Ibge6, candidateIbges, effectiveMonth, flowWindowStart, ct);

        await Task.WhenAll(hospitalsTask, relationsTask);

        var primaryHospitalByIbge = hospitalsTask.Result
            .GroupBy(h => h.Ibge6, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var candidates = candidatesRows.Select(row =>
        {
            var (occ, hasAdj) = HealthRepository.ComputeEffectiveOccupied(
                row.TotalBeds, row.NonIcuTotalBeds, row.PatientDays, row.IcuDays,
                row.ApprovedOutgoingBeds, row.ApprovedIncomingBeds, effectiveBedType, daysInMonth);

            var indicator = OccupancyCalculator.BuildIndicator(
                effectiveBedType, occ, row.TotalBeds, source: "CNES + SIH/SUS", simulated: hasAdj);

            var relation = relationsTask.Result.GetValueOrDefault(row.Ibge6);
            var distanceKm = relation?.DistanceKm ?? OccupancyCalculator.CalculateHaversineKm(
                origin.Latitude, origin.Longitude, row.Latitude, row.Longitude);

            var historicalFlow = relation is null
                ? 0
                : relation.CurrentMonthFlow > 0
                    ? relation.CurrentMonthFlow
                    : (int)Math.Round(relation.RecentAvgFlow, MidpointRounding.AwayFromZero);

            var primaryHospital = primaryHospitalByIbge.GetValueOrDefault(row.Ibge6);

            return new ReceiverCandidate(
                MunicipalityId: row.Ibge6,
                IbgeCode: row.Ibge6,
                MunicipalityName: row.Name,
                HealthRegionId: row.HealthRegionCode,
                HospitalCnes: primaryHospital?.Cnes,
                HospitalName: primaryHospital?.HospitalName,
                DistanceKm: distanceKm,
                HistoricalMonthlyFlow: historicalFlow,
                CurrentIndicator: indicator);
        });

        return OccupancyCalculator.SelectReceivers(
            origin.Ibge6,
            origin.HealthRegionCode,
            effectiveBedType,
            candidates);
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

        await Task.WhenAll(originTask, destinationTask, distanceTask);

        var origin = originTask.Result
            ?? throw new NotFoundException($"Município de origem '{originId}' não encontrado.");
        var destination = destinationTask.Result
            ?? throw new NotFoundException($"Município de destino '{destinationId}' não encontrado.");

        var (originOcc, originAdj) = HealthRepository.ComputeEffectiveOccupied(
            origin.TotalBeds, origin.NonIcuTotalBeds, origin.PatientDays, origin.IcuDays,
            origin.ApprovedOutgoingBeds, origin.ApprovedIncomingBeds, effectiveBedType, daysInMonth);

        var (destOcc, destAdj) = HealthRepository.ComputeEffectiveOccupied(
            destination.TotalBeds, destination.NonIcuTotalBeds, destination.PatientDays, destination.IcuDays,
            destination.ApprovedOutgoingBeds, destination.ApprovedIncomingBeds, effectiveBedType, daysInMonth);

        var originBefore = OccupancyCalculator.BuildIndicator(
            effectiveBedType, originOcc, origin.TotalBeds, source: "CNES + SIH/SUS", simulated: originAdj);
        var destBefore = OccupancyCalculator.BuildIndicator(
            effectiveBedType, destOcc, destination.TotalBeds, source: "CNES + SIH/SUS", simulated: destAdj);

        var distanceKm = string.Equals(origin.Ibge6, destination.Ibge6, StringComparison.OrdinalIgnoreCase)
            ? 0.0
            : Math.Round(
                distanceTask.Result ?? OccupancyCalculator.CalculateHaversineKm(
                    origin.Latitude, origin.Longitude, destination.Latitude, destination.Longitude),
                1,
                MidpointRounding.AwayFromZero);

        if (string.Equals(origin.Ibge6, destination.Ibge6, StringComparison.OrdinalIgnoreCase))
        {
            const string sameCityReason = "Origem e destino devem ser municípios distintos.";
            return new TransferSimulationResponse(
                Feasible: false,
                BlockReason: sameCityReason,
                OriginId: origin.Ibge6,
                OriginName: origin.Name,
                DestinationId: destination.Ibge6,
                DestinationName: destination.Name,
                BedType: effectiveBedType,
                ReferenceMonth: effectiveMonth,
                BedCount: request.BedCount,
                DistanceKm: 0.0,
                OriginBefore: originBefore,
                OriginAfter: OccupancyCalculator.BuildIndicator(effectiveBedType, originBefore.OccupiedBeds, originBefore.TotalBeds, "Simulação SAURU (CNES + SIH/SUS)", simulated: true),
                DestinationBefore: destBefore,
                DestinationAfter: OccupancyCalculator.BuildIndicator(effectiveBedType, destBefore.OccupiedBeds, destBefore.TotalBeds, "Simulação SAURU (CNES + SIH/SUS)", simulated: true),
                Rationale: sameCityReason,
                Source: "Simulação SAURU (CNES + SIH/SUS)",
                Simulated: true);
        }

        var evaluation = OccupancyCalculator.EvaluateTransfer(originBefore, destBefore, request.BedCount);

        var rationale = evaluation.Feasible
            ? string.Format(
                PtBr,
                "Transferência viável (simulação): {0} reduz de {1:0.0}% para {2:0.0}% ({3}), enquanto {4} passa de {5:0.0}% para {6:0.0}% (mantido abaixo do limite crítico de 85,0%; distância em linha reta de {7:0.0} km).",
                origin.Name,
                evaluation.OriginBefore.OccupancyRate,
                evaluation.OriginAfter.OccupancyRate,
                evaluation.OriginAfter.Status,
                destination.Name,
                evaluation.DestinationBefore.OccupancyRate,
                evaluation.DestinationAfter.OccupancyRate,
                distanceKm)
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
            OriginBefore: evaluation.OriginBefore,
            OriginAfter: evaluation.OriginAfter,
            DestinationBefore: evaluation.DestinationBefore,
            DestinationAfter: evaluation.DestinationAfter,
            Rationale: rationale,
            Source: "Simulação SAURU (CNES + SIH/SUS)",
            Simulated: true);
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
