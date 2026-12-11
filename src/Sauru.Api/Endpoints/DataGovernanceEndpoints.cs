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
                string? regionId,
                string? bedType,
                CurrentUser currentUser,
                AccessControlService accessControl,
                HealthRepository repository,
                IConfiguration configuration,
                CancellationToken ct) =>
            {
                var regionCode = regionId?.Trim();
                if (string.IsNullOrWhiteSpace(regionCode))
                    await accessControl.EnsureHasModuleInAnyRegionAsync(currentUser.Id, AppModules.Data, ct);
                else
                    await accessControl.EnsureHasModuleInRegionAsync(currentUser.Id, regionCode, AppModules.Data, ct);

                var defaultMonth = configuration["Sauru:DefaultMonth"] ?? "2026-06";
                var referenceMonth = OccupancyCalculator.NormalizeReferenceMonth(month, defaultMonth);
                var governance = await repository.GetDataGovernanceAsync(referenceMonth, ct);
                if (!string.IsNullOrWhiteSpace(regionCode))
                {
                    var defaultBedType = configuration["Sauru:DefaultBedType"] ?? Contracts.BedTypes.AdultIcu;
                    var effectiveBedType = OccupancyCalculator.NormalizeBedType(bedType, defaultBedType);
                    var coverage = await repository.GetRegionalDataCoverageAsync(regionCode, effectiveBedType, referenceMonth, ct);
                    governance = governance with { Coverage = coverage };
                }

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
            .WithSummary("Retorna a origem das cargas, a cobertura do recorte e o histórico de decisões (RN-10)");
    }
}
