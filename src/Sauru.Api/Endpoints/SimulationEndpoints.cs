using Carter;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;
using Sauru.Api.Services;

namespace Sauru.Api.Endpoints;

public class SimulationEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/municipalities/{ibge6}/receivers", async (
                string ibge6,
                string? bedType,
                string? month,
                CurrentUser currentUser,
                AccessControlService accessControl,
                ISimulationService simulationService,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasAnyModuleForMunicipalityAsync(
                    currentUser.Id,
                    ibge6,
                    [AppModules.Map, AppModules.Planning],
                    ct);
                return Results.Ok(await simulationService.GetReceiversAsync(ibge6, bedType, month, ct));
            })
            .RequireAuthorization()
            .WithTags("Simulation")
            .WithSummary("Seleciona até 3 municípios receptores em status Normal na mesma CIR ordenados por distância (RN-07)");

        app.MapPost("/simulations/transfer", async (
                TransferSimulationRequest request,
                CurrentUser currentUser,
                AccessControlService accessControl,
                ISimulationService simulationService,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasFunctionAsync(currentUser.Id, AppFunctions.RunSimulation, ct);
                await accessControl.EnsureHasModuleForMunicipalityAsync(currentUser.Id, request.OriginId, AppModules.Planning, ct);
                return Results.Ok(await simulationService.SimulateTransferAsync(request, ct));
            })
            .RequireAuthorization()
            .WithTags("Simulation")
            .WithSummary("Simula transferência preventiva (somente leitura) com bloqueio RN-08 para destino >= 85%");

        app.MapPost("/transfers/decisions", async (
                TransferDecisionRequest request,
                CurrentUser currentUser,
                AccessControlService accessControl,
                ISimulationService simulationService,
                CancellationToken ct) =>
            {
                var requiredFunction = ResolveDecisionFunctionId(request.Decision);
                if (requiredFunction.HasValue)
                {
                    await accessControl.EnsureHasFunctionAsync(currentUser.Id, requiredFunction.Value, ct);
                }
                else
                {
                    await accessControl.EnsureHasAnyFunctionAsync(
                        currentUser.Id,
                        [AppFunctions.ApproveTransfer, AppFunctions.RejectTransfer],
                        ct);
                }

                await accessControl.EnsureHasModuleForMunicipalityAsync(currentUser.Id, request.OriginId, AppModules.Planning, ct);
                return Results.Ok(await simulationService.RecordDecisionAsync(request, currentUser.Id, ct));
            })
            .RequireAuthorization()
            .WithTags("Simulation")
            .WithSummary("Registra aprovação ou recusa do gestor regional, atualizando ocupação somente quando aprovada (RN-09)");

        app.MapGet("/transfers/decisions", async (
                string? regionId,
                CurrentUser currentUser,
                AccessControlService accessControl,
                ISimulationService simulationService,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasFunctionAsync(currentUser.Id, AppFunctions.ViewDecisionHistory, ct);
                var allowedRegions = (await accessControl.GetAccessibleRegionCodesAsync(currentUser.Id, ct))
                    .ToHashSet(StringComparer.Ordinal);
                if (!string.IsNullOrWhiteSpace(regionId) && !allowedRegions.Contains(regionId.Trim()))
                    throw new AccessDeniedException("Você não tem permissão para consultar decisões desta Região de Saúde.");

                var decisions = await simulationService.GetDecisionsAsync(regionId, ct);
                return Results.Ok(decisions.Where(d => allowedRegions.Contains(d.HealthRegionId)).ToList());
            })
            .RequireAuthorization()
            .WithTags("Simulation")
            .WithSummary("Lista o histórico recente de decisões de remanejamento registradas");

        app.MapPost("/demo/reset", async (
                CurrentUser currentUser,
                AccessControlService accessControl,
                ISimulationService simulationService,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasFunctionAsync(currentUser.Id, AppFunctions.ResetDemo, ct);
                return Results.Ok(await simulationService.ResetDemoAsync(ct));
            })
            .RequireAuthorization()
            .WithTags("Simulation")
            .WithSummary("Limpa as decisões operacionais registradas e restaura o cenário base oficial da demonstração");
    }

    private static long? ResolveDecisionFunctionId(string? decision) =>
        (decision ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "approved" or "aprovado" or "aprovada" or "aprovar" => AppFunctions.ApproveTransfer,
            "rejected" or "recusado" or "recusada" or "recusar" => AppFunctions.RejectTransfer,
            _ => null
        };
}
