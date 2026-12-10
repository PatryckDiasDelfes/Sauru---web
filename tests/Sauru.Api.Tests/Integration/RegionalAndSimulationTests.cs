using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sauru.Api.Contracts;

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
    public async Task GetRegionalForecasts_Returns7DayForecastAndSeries()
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
    public async Task GetReceivers_ReturnsEligibleSameRegionNormalReceiversOrderedByDistance()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.GetAsync("/municipalities/420360/receivers?bedType=uti_adulto&month=2026-06");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var receivers = await response.Content.ReadFromJsonAsync<List<ReceiverMunicipalityDto>>();
        Assert.NotNull(receivers);
        Assert.NotEmpty(receivers!);

        // Joaçaba is in CIR 42008, Normal (65%), 37.5 km away
        var first = receivers![0];
        Assert.Equal("420900", first.MunicipalityId);
        Assert.Equal("Joaçaba", first.MunicipalityName);
        Assert.Equal(37.5, first.DistanceKm);
        Assert.Equal(OccupancyStatuses.Normal, first.CurrentIndicator.Status);
        Assert.Equal(7, first.SafeReceptionCapacity);
        Assert.True(first.HistoricalMonthlyFlow >= 50);

        // Must NOT include municipalities from CIR 42009 (Videira/Curitibanos/Caçador)
        Assert.DoesNotContain(receivers, r => r.MunicipalityId is "421930" or "420480" or "420300");

        // Must be ordered by distance ascending and capped at 3
        Assert.True(receivers.Count <= 3);
        var orderedDistances = receivers.Select(r => r.DistanceKm).OrderBy(d => d).ToList();
        Assert.Equal(orderedDistances, receivers.Select(r => r.DistanceKm).ToList());
    }

    [Fact]
    public async Task SimulateTransfer_ValidTransfer_DropsOriginOutOfCritical_WithoutMutatingDatabase()
    {
        var client = await fixture.AuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/simulations/transfer",
            new TransferSimulationRequest("420360", "420900", BedTypes.AdultIcu, 2, "2026-06"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var simulation = await response.Content.ReadFromJsonAsync<TransferSimulationResponse>();
        Assert.NotNull(simulation);
        Assert.True(simulation!.Feasible);
        Assert.Null(simulation.BlockReason);
        Assert.True(simulation.Simulated);

        Assert.Equal(90.0, simulation.OriginBefore.OccupancyRate);
        Assert.Equal(70.0, simulation.OriginAfter.OccupancyRate);
        Assert.Equal(OccupancyStatuses.Normal, simulation.OriginAfter.Status);

        Assert.Equal(65.0, simulation.DestinationBefore.OccupancyRate);
        Assert.Equal(70.0, simulation.DestinationAfter.OccupancyRate);
        Assert.True(simulation.DestinationAfter.OccupancyRate < 85.0);

        // Confirm read-only: DB state unchanged after simulation
        var overviewAfterSim = await client.GetFromJsonAsync<RegionalOverviewResponse>(
            "/regions/42008/overview?bedType=uti_adulto&month=2026-06");
        Assert.NotNull(overviewAfterSim);
        var camposNovos = Assert.Single(overviewAfterSim!.Municipalities, m => m.MunicipalityId == "420360");
        Assert.Equal(9, camposNovos.CurrentIndicator.OccupiedBeds);
        Assert.Equal(90.0, camposNovos.CurrentIndicator.OccupancyRate);
    }

    [Fact]
    public async Task SimulateTransfer_UnsafeTransfer_ReturnsFeasibleFalse()
    {
        var client = await fixture.AuthenticatedClientAsync();

        // 26 + 8 = 34 / 40 = 85.0% -> blocked by RN-08 (must remain strictly < 85%)
        var response = await client.PostAsJsonAsync(
            "/simulations/transfer",
            new TransferSimulationRequest("420360", "420900", BedTypes.AdultIcu, 8, "2026-06"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var simulation = await response.Content.ReadFromJsonAsync<TransferSimulationResponse>();
        Assert.NotNull(simulation);
        Assert.False(simulation!.Feasible);
        Assert.False(string.IsNullOrWhiteSpace(simulation.BlockReason));
        Assert.True(simulation.DestinationAfter.OccupancyRate >= 85.0);
    }

    [Fact]
    public async Task TransferDecisions_RejectedKeepsOccupancy_ApprovedUpdatesDb_AndDemoResetRestoresBaseline()
    {
        var client = await fixture.AuthenticatedClientAsync();

        try
        {
            // 1. Rejected decision does NOT change occupancy (RN-09)
            var rejectResponse = await client.PostAsJsonAsync(
                "/transfers/decisions",
                new TransferDecisionRequest("420360", "420900", BedTypes.AdultIcu, 2, "rejected", "2026-06", "Aguardando transporte"));
            Assert.Equal(HttpStatusCode.OK, rejectResponse.StatusCode);
            var rejectedRecord = await rejectResponse.Content.ReadFromJsonAsync<TransferDecisionRecordDto>();
            Assert.NotNull(rejectedRecord);
            Assert.Equal("rejected", rejectedRecord!.Status);

            var afterReject = await client.GetFromJsonAsync<RegionalOverviewResponse>(
                "/regions/42008/overview?bedType=uti_adulto&month=2026-06");
            Assert.Equal(9, afterReject!.Municipalities.Single(m => m.MunicipalityId == "420360").CurrentIndicator.OccupiedBeds);
            Assert.Equal(26, afterReject.Municipalities.Single(m => m.MunicipalityId == "420900").CurrentIndicator.OccupiedBeds);

            // 2. Approved decision updates occupancy in PostgreSQL (RN-09)
            var approveResponse = await client.PostAsJsonAsync(
                "/transfers/decisions",
                new TransferDecisionRequest("420360", "420900", BedTypes.AdultIcu, 2, "approved", "2026-06", "Remanejamento preventivo aprovado"));
            Assert.Equal(HttpStatusCode.OK, approveResponse.StatusCode);
            var approvedRecord = await approveResponse.Content.ReadFromJsonAsync<TransferDecisionRecordDto>();
            Assert.NotNull(approvedRecord);
            Assert.Equal("approved", approvedRecord!.Status);

            var afterApprove = await client.GetFromJsonAsync<RegionalOverviewResponse>(
                "/regions/42008/overview?bedType=uti_adulto&month=2026-06");
            var camposNovosAfter = afterApprove!.Municipalities.Single(m => m.MunicipalityId == "420360");
            var joacabaAfter = afterApprove.Municipalities.Single(m => m.MunicipalityId == "420900");
            Assert.Equal(7, camposNovosAfter.CurrentIndicator.OccupiedBeds);
            Assert.Equal(70.0, camposNovosAfter.CurrentIndicator.OccupancyRate);
            Assert.Equal(OccupancyStatuses.Normal, camposNovosAfter.CurrentIndicator.Status);
            Assert.Equal(28, joacabaAfter.CurrentIndicator.OccupiedBeds);
            Assert.Equal(70.0, joacabaAfter.CurrentIndicator.OccupancyRate);

            // 3. Decision history lists both decisions
            var history = await client.GetFromJsonAsync<List<TransferDecisionRecordDto>>("/transfers/decisions");
            Assert.NotNull(history);
            Assert.True(history!.Count >= 2);
        }
        finally
        {
            // 4. Demo reset restores original baseline occupancy
            var resetResponse = await client.PostAsync("/demo/reset", content: null);
            Assert.Equal(HttpStatusCode.OK, resetResponse.StatusCode);
            var resetPayload = await resetResponse.Content.ReadFromJsonAsync<DemoResetResponse>();
            Assert.NotNull(resetPayload);
            Assert.True(resetPayload!.Reset);
        }

        var restored = await client.GetFromJsonAsync<RegionalOverviewResponse>(
            "/regions/42008/overview?bedType=uti_adulto&month=2026-06");
        Assert.Equal(9, restored!.Municipalities.Single(m => m.MunicipalityId == "420360").CurrentIndicator.OccupiedBeds);
        Assert.Equal(90.0, restored.Municipalities.Single(m => m.MunicipalityId == "420360").CurrentIndicator.OccupancyRate);
        Assert.Equal(26, restored.Municipalities.Single(m => m.MunicipalityId == "420900").CurrentIndicator.OccupiedBeds);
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
