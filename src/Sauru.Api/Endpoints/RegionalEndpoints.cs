using Carter;
using Sauru.Api.Contracts;
using Sauru.Api.Data;
using Sauru.Api.Infra;
using Sauru.Api.Services;

namespace Sauru.Api.Endpoints;

public class RegionalEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/regions", async (
                string? bedType,
                string? month,
                CurrentUser currentUser,
                AccessControlService accessControl,
                IForecastService forecastService,
                CancellationToken ct) =>
            {
                var allowedRegions = (await accessControl.GetAccessibleRegionCodesAsync(currentUser.Id, ct))
                    .ToHashSet(StringComparer.Ordinal);
                var regions = await forecastService.GetRegionsAsync(bedType, month, ct);
                return Results.Ok(regions.Where(r => allowedRegions.Contains(r.RegionId)).ToList());
            })
            .RequireAuthorization()
            .WithTags("Regional")
            .WithSummary("Lista as Regiões de Saúde (CIR) de Santa Catarina autorizadas para o usuário");

        app.MapGet("/regions/{regionCode}/months", async (
                string regionCode,
                string? bedType,
                CurrentUser currentUser,
                AccessControlService accessControl,
                HealthRepository repository,
                IConfiguration configuration,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasRegionAccessAsync(currentUser.Id, regionCode, ct);
                var effectiveBedType = OccupancyCalculator.NormalizeBedType(
                    bedType, configuration["Sauru:DefaultBedType"] ?? BedTypes.AdultIcu);
                return Results.Ok(await repository.GetAvailableMonthsAsync(regionCode.Trim(), effectiveBedType, ct));
            })
            .RequireAuthorization()
            .WithTags("Regional")
            .WithSummary("Lista competências com leitos SUS e dados de internação para a região e o tipo de leito");

        app.MapGet("/regions/{regionCode}/overview", async (
                string regionCode,
                string? bedType,
                string? month,
                CurrentUser currentUser,
                AccessControlService accessControl,
                IForecastService forecastService,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasAnyModuleInRegionAsync(
                    currentUser.Id,
                    regionCode,
                    [AppModules.Overview, AppModules.Map],
                    ct);
                return Results.Ok(await forecastService.GetRegionalOverviewAsync(regionCode, bedType, month, ct));
            })
            .RequireAuthorization()
            .WithTags("Regional")
            .WithSummary("Retorna a visão geral regional com alertas críticos no topo, KPIs, série de capacidade e mapa estadual");

        app.MapGet("/regions/{regionCode}/forecasts", async (
                string regionCode,
                string? municipalityId,
                string? bedType,
                string? month,
                CurrentUser currentUser,
                AccessControlService accessControl,
                IForecastService forecastService,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasModuleInRegionAsync(currentUser.Id, regionCode, AppModules.Forecasts, ct);
                if (!string.IsNullOrWhiteSpace(municipalityId))
                    await accessControl.EnsureHasModuleForMunicipalityAsync(currentUser.Id, municipalityId, AppModules.Forecasts, ct);

                return Results.Ok(await forecastService.GetMunicipalityForecastAsync(regionCode, municipalityId, bedType, month, ct));
            })
            .RequireAuthorization()
            .WithTags("Regional")
            .WithSummary("Compara a demanda projetada com a capacidade de referência em leitos-dia na próxima competência");

        app.MapGet("/municipalities/{ibge6}", async (
                string ibge6,
                string? bedType,
                string? month,
                CurrentUser currentUser,
                AccessControlService accessControl,
                IForecastService forecastService,
                CancellationToken ct) =>
            {
                await accessControl.EnsureHasModuleForMunicipalityAsync(currentUser.Id, ibge6, AppModules.Cities, ct);
                return Results.Ok(await forecastService.GetMunicipalityDetailAsync(ibge6, bedType, month, ct));
            })
            .RequireAuthorization()
            .WithTags("Regional")
            .WithSummary("Retorna diagnóstico completo do município com leitos UTI Adulto, Clínico, composição CID-10 e fluxos");
    }
}
