using Carter;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;
using Sauru.Api.Services;

namespace Sauru.Api.Endpoints;

public class AgentEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("/agent/chat", async (
                AgentChatRequest request,
                CurrentUser currentUser,
                AccessControlService accessControl,
                AgentOrchestratorService orchestrator,
                IConfiguration configuration,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasFunctionAsync(currentUser.Id, AppFunctions.UseAssistantAgent, ct);

                var defaultRegion = configuration["Sauru:DefaultRegion"] ?? "42008";
                var targetRegion = string.IsNullOrWhiteSpace(request.RegionId)
                    ? defaultRegion
                    : request.RegionId.Trim();

                await accessControl.EnsureHasRegionAccessAsync(currentUser.Id, targetRegion, ct);
                if (!string.IsNullOrWhiteSpace(request.OriginMunicipalityId))
                    await accessControl.EnsureHasRegionAccessForMunicipalityAsync(currentUser.Id, request.OriginMunicipalityId, ct);

                return Results.Ok(await orchestrator.ChatAsync(request, ct));
            })
            .RequireAuthorization()
            .WithTags("Agent")
            .WithSummary("Orquestra o Agente Inteligente com Function Calling (previsão regional, receptores e simulação com guardrail RN-08)");
    }
}
