using Carter;
using Sauru.Api.Data;
using Sauru.Api.Infra;
using Sauru.Api.Services;

namespace Sauru.Api.Endpoints;

public class DataGovernanceEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/data/governance", async (
                string? month,
                CurrentUser currentUser,
                AccessControlService accessControl,
                HealthRepository repository,
                IConfiguration configuration,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasModuleInAnyRegionAsync(currentUser.Id, AppModules.Data, ct);

                var defaultMonth = configuration["Sauru:DefaultMonth"] ?? "2026-06";
                var referenceMonth = OccupancyCalculator.NormalizeReferenceMonth(month, defaultMonth);
                var governance = await repository.GetDataGovernanceAsync(referenceMonth, ct);

                if (!await accessControl.HasFunctionAsync(currentUser.Id, AppFunctions.ViewDecisionHistory, ct))
                {
                    governance = governance with { RecentDecisions = [] };
                }
                else
                {
                    var allowedRegions = (await accessControl.GetAccessibleRegionCodesAsync(currentUser.Id, ct))
                        .ToHashSet(StringComparer.Ordinal);
                    governance = governance with
                    {
                        RecentDecisions = governance.RecentDecisions
                            .Where(d => allowedRegions.Contains(d.HealthRegionId))
                            .ToList()
                    };
                }

                return Results.Ok(governance);
            })
            .RequireAuthorization()
            .WithTags("DataGovernance")
            .WithSummary("Retorna fontes oficiais carregadas, volumetria, decisões recentes e aviso de transparência (RN-10)");
    }
}
