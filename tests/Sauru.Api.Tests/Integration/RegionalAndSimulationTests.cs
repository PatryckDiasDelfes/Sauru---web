using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sauru.Api.Contracts;
using Sauru.Api.Infra;

namespace Sauru.Api.Tests.Integration;

[Collection("sauru-api")]
public class RegionalAndSimulationTests(ApiFixture fixture)
{
    [Fact]
    public async Task GetRegions_ReturnsSeededHealthRegions()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.GetAsync("/regions");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var regions = await response.Content.ReadFromJsonAsync<List<RegionSummaryDto>>();
        Assert.NotNull(regions);
        Assert.Contains(regions!, r => r.RegionId == "42008" && r.Name == "Meio Oeste");
        Assert.Contains(regions!, r => r.RegionId == "42009");
    }

    [Fact]
    public async Task GetAvailableMonths_UsesSameMunicipalityAndMonthForBothSources()
    {
        using var client = await fixture.AuthenticatedClientAsync();

        var icu = await client.GetFromJsonAsync<string[]>("/regions/42008/months?bedType=uti_adulto");
        Assert.Equal(new[] { "2027-01", "2026-07", "2026-06", "2026-05", "2026-04" }, icu);

        var clinical = await client.GetFromJsonAsync<string[]>("/regions/42008/months?bedType=clinico");
        Assert.Equal(new[] { "2026-08", "2026-06", "2026-05", "2026-04" }, clinical);

        var otherRegion = await client.GetFromJsonAsync<string[]>("/regions/42009/months?bedType=uti_adulto");
        Assert.Equal(new[] { "2026-06" }, otherRegion);
    }

    [Fact]
    public async Task GetAvailableMonths_EnforcesRegionPermissions()
    {
        using var client = await fixture.StandardUserClientAsync();

        using var allowed = await client.GetAsync("/regions/42008/months");
        using var denied = await client.GetAsync("/regions/42009/months");

        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task Occupancy_DistinguishesExplicitZeroFromMissingAdmissions()
    {
        using var client = await fixture.AuthenticatedClientAsync();
        const string filters = "?bedType=uti_adulto&month=2026-07";
        var overview = await client.GetFromJsonAsync<RegionalOverviewResponse>("/regions/42008/overview" + filters);
        Assert.NotNull(overview);

        var zero = Assert.Single(overview.Municipalities, m => m.MunicipalityId == "420360");
        Assert.True(zero.CurrentIndicator.HasOccupancyData);
        Assert.Equal(0.0, zero.CurrentIndicator.OccupancyRate);
        Assert.Equal(10, zero.CurrentIndicator.AvailableBeds);
        Assert.Equal(OccupancyStatuses.Normal, zero.CurrentIndicator.Status);
        Assert.True(Assert.Single(zero.Hospitals).CurrentIndicator.HasOccupancyData);

        var missing = Assert.Single(overview.Municipalities, m => m.MunicipalityId == "420900");
        Assert.False(missing.CurrentIndicator.HasOccupancyData);
        Assert.Equal(20, missing.CurrentIndicator.TotalBeds);
        Assert.Equal(0, missing.CurrentIndicator.AvailableBeds);
        Assert.Equal(OccupancyStatuses.NoData, missing.CurrentIndicator.Status);
        Assert.False(missing.Forecast7dIndicator.HasOccupancyData);
        Assert.False(Assert.Single(missing.Hospitals).CurrentIndicator.HasOccupancyData);

        Assert.False(overview.Kpis.HasOccupancyData);
        Assert.Empty(overview.Alerts);
        Assert.False(Assert.Single(overview.CapacitySeries, p => p.Month == "2026-07").HasOccupancyData);
        Assert.True(Assert.Single(overview.CapacitySeries, p => p.Month == "2026-06").HasOccupancyData);
        Assert.False(Assert.Single(overview.TerritoryMap, p => p.Hub == "Lages").HasOccupancyData);

        var forecast = await client.GetFromJsonAsync<MunicipalityForecastResponse>(
            "/regions/42008/forecasts" + filters + "&municipalityId=420900");
        Assert.NotNull(forecast);
        Assert.False(forecast.CurrentIndicator.HasOccupancyData);
        Assert.False(forecast.ExceedsCriticalLimit);
        Assert.Null(forecast.BedDayForecast);

        var receivers = await client.GetFromJsonAsync<List<ReceiverMunicipalityDto>>("/municipalities/420360/receivers" + filters);
        Assert.NotNull(receivers);
        Assert.Empty(receivers);
    }

    [Fact]
    public async Task GetRegionalOverview_ReturnsCriticalAlertsOnTop_AndRequiredJsonContractFields()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.GetAsync("/regions/42008/overview?bedType=uti_adulto&month=2026-06");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rawJson = await response.Content.ReadAsStringAsync();

        // Validate AGENTS.md §2 required JSON contract field names explicitly
        using var doc = JsonDocument.Parse(rawJson);
        var root = doc.RootElement;
        var kpisEl = root.GetProperty("kpis");
        Assert.True(kpisEl.TryGetProperty("taxa_ocupacao", out _));
        Assert.True(kpisEl.TryGetProperty("leitos_totais", out _));
        Assert.True(kpisEl.TryGetProperty("leitos_ocupados", out _));
        Assert.True(kpisEl.TryGetProperty("leitos_disponiveis", out _));

        var overview = JsonSerializer.Deserialize<RegionalOverviewResponse>(rawJson);
        Assert.NotNull(overview);
        Assert.Equal("42008", overview!.Region.RegionId);
        Assert.Equal(BedTypes.AdultIcu, overview.BedType);
        Assert.Equal("2026-06", overview.ReferenceMonth);

        // RN-06: Critical hospital/municipality appears as alert on top
        Assert.NotEmpty(overview.Alerts);
        var camposNovosAlert = Assert.Single(overview.Alerts, a => a.MunicipalityId == "420360");
        Assert.Equal(90.0, camposNovosAlert.CurrentIndicator.OccupancyRate);
        Assert.Equal(10, camposNovosAlert.CurrentIndicator.TotalBeds);
        Assert.Equal(9, camposNovosAlert.CurrentIndicator.OccupiedBeds);
        Assert.Equal(1, camposNovosAlert.CurrentIndicator.AvailableBeds);
        Assert.Equal(OccupancyStatuses.Critical, camposNovosAlert.CurrentIndicator.Status);

        // Verify both CIR 42008 municipalities with ICU beds
        var joacaba = Assert.Single(overview.Municipalities, m => m.MunicipalityId == "420900");
        Assert.Equal(65.0, joacaba.CurrentIndicator.OccupancyRate);
        Assert.Equal(40, joacaba.CurrentIndicator.TotalBeds);
        Assert.Equal(26, joacaba.CurrentIndicator.OccupiedBeds);
        Assert.Equal(14, joacaba.CurrentIndicator.AvailableBeds);
        Assert.Equal(OccupancyStatuses.Normal, joacaba.CurrentIndicator.Status);
    }

    [Fact]
    public async Task GetRegionalForecasts_ReturnsMonthlyBedDaysAndThe7DaySeries()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.GetAsync("/regions/42008/forecasts?municipalityId=420360&bedType=uti_adulto&month=2026-06");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var forecast = await response.Content.ReadFromJsonAsync<MunicipalityForecastResponse>();
        Assert.NotNull(forecast);
        Assert.Equal("420360", forecast!.MunicipalityId);
        Assert.Equal("Campos Novos", forecast.MunicipalityName);
        Assert.True(forecast.ForecastAdmissions7d > 0);
        Assert.NotEqual(default, forecast.CalculatedAt);
        Assert.NotEmpty(forecast.ObservedSeries);
        Assert.NotEmpty(forecast.ProjectedSeries);
        Assert.True(forecast.ExceedsCriticalLimit);

        var projection = Assert.IsType<BedDayForecastDto>(forecast.BedDayForecast);
        Assert.Equal(new DateOnly(2026, 7, 1), projection.WindowStart);
        Assert.Equal(new DateOnly(2026, 7, 31), projection.WindowEnd);
        Assert.Equal("2026-06", projection.CapacityReferenceMonth);
        Assert.Equal(310L, projection.CapacityBedDays);
        Assert.Equal(251L, projection.DemandBedDays);
        Assert.Equal(59L, projection.MarginBedDays);
        Assert.Equal(0L, projection.DeficitBedDays);
        Assert.Equal(OccupancyStatuses.Attention, projection.Status);

        var clinicalForecast = await client.GetFromJsonAsync<MunicipalityForecastResponse>(
            "/regions/42008/forecasts?municipalityId=420360&bedType=clinico&month=2026-06");
        var clinicalProjection = Assert.IsType<BedDayForecastDto>(clinicalForecast?.BedDayForecast);
        Assert.Equal(projection.WindowStart, clinicalProjection.WindowStart);
        Assert.Equal(28, clinicalProjection.ReferenceBeds);
        Assert.Equal(868L, clinicalProjection.CapacityBedDays);
        Assert.Equal(910L, clinicalProjection.DemandBedDays);
        Assert.Equal(42L, clinicalProjection.DeficitBedDays);
        Assert.Equal(OccupancyStatuses.Critical, clinicalProjection.Status);
    }

    [Fact]
    public async Task GetMunicipalityDetail_ReturnsBothBedTypesAndDemandComposition()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.GetAsync("/municipalities/420360?bedType=uti_adulto&month=2026-06");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var detail = await response.Content.ReadFromJsonAsync<MunicipalityDetailResponse>();
        Assert.NotNull(detail);
        Assert.Equal("420360", detail!.Municipality.IbgeCode);
        Assert.Equal(10, detail.AdultIcuIndicator.TotalBeds);
        Assert.Equal(9, detail.AdultIcuIndicator.OccupiedBeds);
        Assert.Equal(28, detail.ClinicalIndicator.TotalBeds);
        Assert.NotEmpty(detail.DemandComposition);
        Assert.True(detail.OutboundFlowMonth > 0);
    }

    [Fact]
    public async Task GetReceivers_ReturnsProjectedHeadroomAndDistinguishesMissingFlowHistory()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.GetAsync("/municipalities/420360/receivers?bedType=uti_adulto&month=2026-06");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var receivers = await response.Content.ReadFromJsonAsync<List<ReceiverMunicipalityDto>>();
        Assert.NotNull(receivers);
        Assert.NotEmpty(receivers!);

        var first = Assert.Single(receivers);
        Assert.Equal("420900", first.MunicipalityId);
        Assert.Equal("Joaçaba", first.MunicipalityName);
        Assert.Equal(37.5, first.DistanceKm);
        Assert.Equal(9, first.SafeReceptionCapacity);
        Assert.Equal(50, first.HistoricalMonthlyFlow);
        Assert.True(first.HasFlowHistory);
        var projection = Assert.IsType<BedDayForecastDto>(first.ProjectedDemand);
        Assert.Equal(OccupancyStatuses.Normal, projection.Status);
        Assert.Equal(771L, projection.DemandBedDays);
        Assert.Contains("Média observada", first.RankingReason);

        // Must NOT include municipalities from CIR 42009 (Videira/Curitibanos/Caçador)
        Assert.DoesNotContain(receivers, r => r.MunicipalityId is "421930" or "420480" or "420300");

        var missingHistory = await client.GetFromJsonAsync<List<ReceiverMunicipalityDto>>(
            "/municipalities/420360/receivers?bedType=uti_adulto&month=2027-01");
        var eligibleWithoutHistory = Assert.Single(missingHistory!);
        Assert.Equal(first.MunicipalityId, eligibleWithoutHistory.MunicipalityId);
        Assert.False(eligibleWithoutHistory.HasFlowHistory);
        Assert.Equal(7, eligibleWithoutHistory.SafeReceptionCapacity);
        Assert.Contains("Sem histórico de fluxo", eligibleWithoutHistory.RankingReason);
    }

    [Fact]
    public async Task SimulateTransfer_ValidTransfer_DropsOriginOutOfCritical_WithoutMutatingDatabase()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/simulations/transfer",
            new TransferSimulationRequest("420360", "420900", BedTypes.AdultIcu, 2, "2027-01"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var simulation = await response.Content.ReadFromJsonAsync<TransferSimulationResponse>();
        Assert.NotNull(simulation);
        Assert.True(simulation!.Feasible);
        Assert.Null(simulation.BlockReason);
        Assert.True(simulation.Simulated);

        var window = Assert.IsType<TransferWindowDto>(simulation.ProjectedWindow);
        Assert.Equal(new DateOnly(2027, 2, 1), window.OriginBefore.WindowStart);
        Assert.Equal(new DateOnly(2027, 2, 28), window.OriginBefore.WindowEnd);
        Assert.Equal(56L, window.TransferredBedDays);
        Assert.Equal(90.0, window.OriginBefore.PressurePercent);
        Assert.Equal(70.0, window.OriginAfter.PressurePercent);
        Assert.Equal(65.0, window.DestinationBefore.PressurePercent);
        Assert.Equal(70.0, window.DestinationAfter.PressurePercent);
        Assert.True(window.OriginLeavesCritical);
        Assert.True(window.DestinationBelowLimit);

        // Confirm read-only: DB state unchanged after simulation
        var overviewAfterSim = await client.GetFromJsonAsync<RegionalOverviewResponse>(
            "/regions/42008/overview?bedType=uti_adulto&month=2027-01");
        Assert.NotNull(overviewAfterSim);
        var camposNovos = Assert.Single(overviewAfterSim!.Municipalities, m => m.MunicipalityId == "420360");
        Assert.Equal(9, camposNovos.CurrentIndicator.OccupiedBeds);
        Assert.Equal(90.0, camposNovos.CurrentIndicator.OccupancyRate);
        var unchangedForecast = await client.GetFromJsonAsync<MunicipalityForecastResponse>(
            "/regions/42008/forecasts?municipalityId=420360&bedType=uti_adulto&month=2027-01");
        Assert.Equal(90.0, unchangedForecast!.BedDayForecast!.PressurePercent);
    }

    [Fact]
    public async Task SimulateTransfer_UnsafeTransfer_ReturnsFeasibleFalse()
    {
        var client = await fixture.AuthenticatedClientAsync();

        // 26 + 8 = 34 / 40 = 85.0% -> blocked by RN-08 (must remain strictly < 85%)
        var response = await client.PostAsJsonAsync(
            "/simulations/transfer",
            new TransferSimulationRequest("420360", "420900", BedTypes.AdultIcu, 8, "2027-01"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var simulation = await response.Content.ReadFromJsonAsync<TransferSimulationResponse>();
        Assert.NotNull(simulation);
        Assert.False(simulation!.Feasible);
        Assert.False(string.IsNullOrWhiteSpace(simulation.BlockReason));
        var window = Assert.IsType<TransferWindowDto>(simulation.ProjectedWindow);
        Assert.Equal(85.0, window.DestinationAfter.PressurePercent);
        Assert.False(window.DestinationBelowLimit);

        using var approval = await client.PostAsJsonAsync(
            "/transfers/decisions",
            new TransferDecisionRequest("420360", "420900", BedTypes.AdultIcu, 8, "approved", "2027-01"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, approval.StatusCode);
    }

    [Fact]
    public async Task TransferBetweenRegionsIsRejectedEvenWhenBothRegionsAreAuthorized()
    {
        using var client = await fixture.AuthenticatedClientAsync();
        using var simulation = await client.PostAsJsonAsync(
            "/simulations/transfer",
            new TransferSimulationRequest("420360", "421930", BedTypes.AdultIcu, 2, "2026-06"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, simulation.StatusCode);
        var problem = await simulation.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("mesma Região de Saúde", problem.GetProperty("detail").GetString() ?? string.Empty);

        foreach (var decision in new[] { "approved", "rejected" })
        {
            using var response = await client.PostAsJsonAsync(
                "/transfers/decisions",
                new TransferDecisionRequest("420360", "421930", BedTypes.AdultIcu, 2, decision, "2026-06"));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        }

        var history = await client.GetFromJsonAsync<List<TransferDecisionRecordDto>>("/transfers/decisions");
        Assert.DoesNotContain(history!, item => item.OriginId == "420360" && item.DestinationId == "421930");
    }

    [Fact]
    public async Task TransferRequiresPlanningAccessInTheDestinationRegion()
    {
        using var manager = await fixture.AuthenticatedClientAsync();
        var users = await manager.GetFromJsonAsync<List<UserSummaryDto>>("/users");
        var standard = Assert.Single(users!, user => user.Login == ApiFixture.StandardUserLogin);
        var permissionsUrl = $"/permissions/users/{standard.Id}";
        var original = Assert.IsType<UserPermissionsDto>(await manager.GetFromJsonAsync<UserPermissionsDto>(permissionsUrl));

        try
        {
            using var grant = await manager.PutAsJsonAsync(permissionsUrl, new UserPermissionsDto(
                Modules:
                [
                    new ModulePermissionInput("42008", AppModules.Planning),
                    new ModulePermissionInput("42009", AppModules.Overview)
                ],
                Functions: [AppFunctions.RunSimulation, AppFunctions.ApproveTransfer, AppFunctions.RejectTransfer]));
            Assert.Equal(HttpStatusCode.NoContent, grant.StatusCode);

            using var user = await fixture.StandardUserClientAsync();
            using var allowed = await user.PostAsJsonAsync(
                "/simulations/transfer",
                new TransferSimulationRequest("420360", "420900", BedTypes.AdultIcu, 2, "2026-06"));
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

            using var forbidden = await user.PostAsJsonAsync(
                "/simulations/transfer",
                new TransferSimulationRequest("420360", "421930", BedTypes.AdultIcu, 2, "2026-06"));
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

            foreach (var decision in new[] { "approved", "rejected" })
            {
                using var response = await user.PostAsJsonAsync(
                    "/transfers/decisions",
                    new TransferDecisionRequest("420360", "421930", BedTypes.AdultIcu, 2, decision, "2026-06"));
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }
        }
        finally
        {
            using var restore = await manager.PutAsJsonAsync(permissionsUrl, original);
            restore.EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task TransferDecisions_ApplyOnlyApprovedTransfersToTheProjectedWindow()
    {
        using var client = await fixture.AuthenticatedClientAsync();
        const string originForecast = "/regions/42008/forecasts?municipalityId=420360&bedType=uti_adulto&month=2027-01";
        const string destinationForecast = "/regions/42008/forecasts?municipalityId=420900&bedType=uti_adulto&month=2027-01";
        const string overview = "/regions/42008/overview?bedType=uti_adulto&month=2027-01";

        try
        {
            using var rejection = await client.PostAsJsonAsync(
                "/transfers/decisions",
                new TransferDecisionRequest("420360", "420900", BedTypes.AdultIcu, 2, "rejected", "2027-01"));
            var rejected = await rejection.Content.ReadFromJsonAsync<TransferDecisionRecordDto>();
            Assert.Equal(HttpStatusCode.OK, rejection.StatusCode);
            Assert.Equal("rejected", rejected?.Status);
            var unchanged = await client.GetFromJsonAsync<MunicipalityForecastResponse>(originForecast);
            Assert.Equal(90.0, unchanged!.BedDayForecast!.PressurePercent);

            using var approval = await client.PostAsJsonAsync(
                "/transfers/decisions",
                new TransferDecisionRequest("420360", "420900", BedTypes.AdultIcu, 2, "approved", "2027-01"));
            Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
            var recorded = Assert.IsType<TransferDecisionRecordDto>(
                await approval.Content.ReadFromJsonAsync<TransferDecisionRecordDto>());
            Assert.Equal("2027-02", recorded.ForecastMonth);
            Assert.Equal(90.0, recorded.OriginRateBefore);
            Assert.Equal(70.0, recorded.OriginRateAfter);
            Assert.Equal(65.0, recorded.DestinationRateBefore);
            Assert.Equal(70.0, recorded.DestinationRateAfter);

            var origin = await client.GetFromJsonAsync<MunicipalityForecastResponse>(originForecast);
            var destination = await client.GetFromJsonAsync<MunicipalityForecastResponse>(destinationForecast);
            Assert.Equal(196L, origin!.BedDayForecast!.DemandBedDays);
            Assert.Equal(784L, destination!.BedDayForecast!.DemandBedDays);

            var baseline = await client.GetFromJsonAsync<RegionalOverviewResponse>(overview);
            Assert.Equal(9, baseline!.Municipalities.Single(m => m.MunicipalityId == "420360").CurrentIndicator.OccupiedBeds);
            Assert.Equal(26, baseline.Municipalities.Single(m => m.MunicipalityId == "420900").CurrentIndicator.OccupiedBeds);

            var history = await client.GetFromJsonAsync<List<TransferDecisionRecordDto>>("/transfers/decisions");
            Assert.Contains(history!, row => row.Id == recorded.Id && row.ForecastMonth == "2027-02");
            Assert.Contains(history!, row => row.Id == rejected!.Id && row.Status == "rejected");
        }
        finally
        {
            using var reset = await client.PostAsync("/demo/reset", content: null);
            Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        }

        var restored = await client.GetFromJsonAsync<MunicipalityForecastResponse>(originForecast);
        Assert.Equal(90.0, restored!.BedDayForecast!.PressurePercent);
    }

    [Fact]
    public async Task ConcurrentApprovals_RevalidateCapacityUnderTheSameWindowLock()
    {
        using var client = await fixture.AuthenticatedClientAsync();
        var decision = new TransferDecisionRequest("420360", "420900", BedTypes.AdultIcu, 4, "approved", "2027-01");

        try
        {
            var responses = await Task.WhenAll(
                client.PostAsJsonAsync("/transfers/decisions", decision),
                client.PostAsJsonAsync("/transfers/decisions", decision));
            using var first = responses[0];
            using var second = responses[1];

            Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            using var blocked = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.UnprocessableEntity);
            var problem = await blocked.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Contains("85%", problem.GetProperty("detail").GetString());
        }
        finally
        {
            using var reset = await client.PostAsync("/demo/reset", content: null);
            Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        }
    }

    [Fact]
    public async Task GetDataGovernance_ReturnsSourcesRecordCountsAndTransparencyNotice()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.GetAsync("/data/governance");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var governance = await response.Content.ReadFromJsonAsync<DataGovernanceResponse>();
        Assert.NotNull(governance);
        Assert.NotEmpty(governance!.Sources);
        Assert.True(governance.TotalLoadedRecords > 0);
        Assert.False(string.IsNullOrWhiteSpace(governance.TransparencyNotice));
        Assert.Contains(governance.Sources, s => s.Source.Contains("CNES", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(governance.Sources, s => s.Source.Contains("SIH", StringComparison.OrdinalIgnoreCase));
    }
}
