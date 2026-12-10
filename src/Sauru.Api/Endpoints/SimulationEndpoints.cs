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
            .WithSummary("Ordena até 3 destinos elegíveis na mesma CIR pelo fluxo histórico, distância e pressão projetada (RN-07)");

        app.MapPost("/simulations/transfer", async (
                TransferSimulationRequest request,
                CurrentUser currentUser,
                AccessControlService accessControl,
                ISimulationService simulationService,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasFunctionAsync(currentUser.Id, AppFunctions.RunSimulation, ct);
                await accessControl.EnsureHasModuleForMunicipalityAsync(currentUser.Id, request.OriginId, AppModules.Planning, ct);
                await accessControl.EnsureHasModuleForMunicipalityAsync(currentUser.Id, request.DestinationId, AppModules.Planning, ct);
                return Results.Ok(await simulationService.SimulateTransferAsync(request, ct));
            })
            .RequireAuthorization()
            .WithTags("Simulation")
            .WithSummary("Simula remanejamento na janela mensal e bloqueia destinos que atingiriam 85% (RN-08)");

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
                await accessControl.EnsureHasModuleForMunicipalityAsync(currentUser.Id, request.DestinationId, AppModules.Planning, ct);
                return Results.Ok(await simulationService.RecordDecisionAsync(request, currentUser.Id, ct));
            })
            .RequireAuthorization()
            .WithTags("Simulation")
            .WithSummary("Registra a decisão simulada e aplica os remanejamentos aprovados à janela projetada (RN-09)");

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
