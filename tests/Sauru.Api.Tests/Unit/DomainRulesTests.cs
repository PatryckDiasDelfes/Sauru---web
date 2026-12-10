using Sauru.Api.Contracts;
using Sauru.Api.Services;

namespace Sauru.Api.Tests.Unit;

public class DomainRulesTests
{
    // ========================================================================
    // RN-03: Occupancy Rate = occupied / total * 100, occupied clamped <= total
    // ========================================================================

    [Fact]
    public void BuildIndicator_CalculatesOccupancyRateAndAvailableBeds_PerRn03()
    {
        var indicator = OccupancyCalculator.BuildIndicator(
            BedTypes.AdultIcu,
            occupiedBeds: 7,
            totalBeds: 8,
            source: "CNES + SIH/SUS",
            simulated: false);

        Assert.Equal(BedTypes.AdultIcu, indicator.BedType);
        Assert.Equal(87.5, indicator.OccupancyRate);
        Assert.Equal(8, indicator.TotalBeds);
        Assert.Equal(7, indicator.OccupiedBeds);
        Assert.Equal(1, indicator.AvailableBeds);
        Assert.Equal(OccupancyStatuses.Critical, indicator.Status);
        Assert.Equal("CNES + SIH/SUS", indicator.Source);
        Assert.False(indicator.Simulated);
    }

    [Theory]
    [InlineData(14, 10, 10, 0, 100.0)]
    [InlineData(-3, 10, 0, 10, 0.0)]
    [InlineData(5, 0, 0, 0, 0.0)]
    public void BuildIndicator_ClampsOccupiedBeds_WithinZeroAndTotal_PerRn03(
        int inputOccupied,
        int inputTotal,
        int expectedOccupied,
        int expectedAvailable,
        double expectedRate)
    {
        var indicator = OccupancyCalculator.BuildIndicator(BedTypes.AdultIcu, inputOccupied, inputTotal);

        Assert.Equal(expectedOccupied, indicator.OccupiedBeds);
        Assert.Equal(expectedAvailable, indicator.AvailableBeds);
        Assert.Equal(expectedRate, indicator.OccupancyRate);
        Assert.True(indicator.OccupiedBeds <= indicator.TotalBeds);
        Assert.True(indicator.OccupiedBeds >= 0);
    }

    // ========================================================================
    // RN-04: < 75 Normal, 75..85 Atenção, > 85 Crítico
    // ========================================================================

    [Theory]
    [InlineData(0.0, OccupancyStatuses.Normal)]
    [InlineData(65.0, OccupancyStatuses.Normal)]
    [InlineData(74.9, OccupancyStatuses.Normal)]
    [InlineData(75.0, OccupancyStatuses.Attention)]
    [InlineData(80.0, OccupancyStatuses.Attention)]
    [InlineData(85.0, OccupancyStatuses.Attention)]
    [InlineData(85.1, OccupancyStatuses.Critical)]
    [InlineData(90.0, OccupancyStatuses.Critical)]
    [InlineData(100.0, OccupancyStatuses.Critical)]
    public void ClassifyStatus_MatchesRn04Thresholds(double occupancyRate, string expectedStatus)
    {
        var status = OccupancyCalculator.ClassifyStatus(occupancyRate);

        Assert.Equal(expectedStatus, status);
    }

    // ========================================================================
    // RN-05: 7-day forecast using same-period historical avg + recent trend
    // ========================================================================

    [Fact]
    public void ForecastNext7Days_AppliesHistoricalAverageAndUpwardTrend_WithCalculatedTimestamp_PerRn05()
    {
        var calculatedAt = new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc);

        var result = OccupancyCalculator.ForecastNext7Days(
            bedType: BedTypes.AdultIcu,
            totalBeds: 10,
            currentOccupiedBeds: 8,
            currentMonthAdmissions: 345,
            historicalSameMonthAvgAdmissions: 300.0,
            recentTrendRatio: 1.15,
            daysInMonth: 30,
            calculatedAt: calculatedAt);

        // 300 * 1.15 * (7 / 30) = 80.5 -> 81 admissions in next 7 days
        Assert.InRange(result.ForecastAdmissions7d, 80, 81);
        Assert.Equal(15.0, result.TrendPercent);
        Assert.Equal(calculatedAt, result.CalculatedAt);
        Assert.True(result.ForecastIndicator.OccupiedBeds >= 9);
        Assert.Equal(OccupancyStatuses.Critical, result.ForecastIndicator.Status);
        Assert.True(result.ForecastIndicator.Simulated);
    }

    [Fact]
    public void ForecastNext7Days_ReflectsDownwardTrend_PerRn05()
    {
        var calculatedAt = new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc);

        var result = OccupancyCalculator.ForecastNext7Days(
            bedType: BedTypes.AdultIcu,
            totalBeds: 40,
            currentOccupiedBeds: 26,
            currentMonthAdmissions: 900,
            historicalSameMonthAvgAdmissions: 1200.0,
            recentTrendRatio: 0.85,
            daysInMonth: 30,
            calculatedAt: calculatedAt);

        // 1200 * 0.85 * (7 / 30) = 238
        Assert.Equal(238, result.ForecastAdmissions7d);
        Assert.Equal(-15.0, result.TrendPercent);
        Assert.True(result.ForecastIndicator.OccupancyRate < 65.0);
    }

    [Theory]
    [InlineData(BedTypes.AdultIcu, 120.0)]
    [InlineData(BedTypes.Clinical, 480.0)]
    public void EstimateBedDays_AllocatesRecordedDaysToTheSelectedBedType(string bedType, double expected)
    {
        var days = OccupancyCalculator.EstimateBedDays(
            bedType, patientDays: 1500, icuDays: 300, selectedBeds: 20, familyBeds: 50);

        Assert.Equal(expected, days, precision: 6);
    }

    [Theory]
    [InlineData(0L, OccupancyStatuses.Normal, 300L, 0L)]
    [InlineData(255L, OccupancyStatuses.Attention, 45L, 0L)]
    [InlineData(256L, OccupancyStatuses.Critical, 44L, 0L)]
    [InlineData(300L, OccupancyStatuses.Critical, 0L, 0L)]
    [InlineData(301L, OccupancyStatuses.Critical, 0L, 1L)]
    public void ForecastNextMonth_SeparatesCriticalPressureFromCapacityDeficit(
        long demand, string status, long margin, long deficit)
    {
        var reference = new DateOnly(2026, 5, 1);
        var projection = Assert.IsType<BedDayForecastDto>(OccupancyCalculator.ForecastNextMonth(
            reference, [new(reference, 10, demand * 31.0 / 30.0)]));

        Assert.Equal(new DateOnly(2026, 6, 1), projection.WindowStart);
        Assert.Equal(new DateOnly(2026, 6, 30), projection.WindowEnd);
        Assert.Equal("2026-05", projection.CapacityReferenceMonth);
        Assert.Equal("mensal", projection.Granularity);
        Assert.Equal(10, projection.ReferenceBeds);
        Assert.Equal(300L, projection.CapacityBedDays);
        Assert.Equal(demand, projection.DemandBedDays);
        Assert.Equal(status, projection.Status);
        Assert.Equal(margin, projection.MarginBedDays);
        Assert.Equal(deficit, projection.DeficitBedDays);
        Assert.Equal(100.0 * demand / 300, projection.PressurePercent);
    }

    [Fact]
    public void ForecastNextMonth_UsesTheTargetSeasonAndTheRealLeapMonthDuration()
    {
        var reference = new DateOnly(2024, 1, 1);
        var projection = Assert.IsType<BedDayForecastDto>(OccupancyCalculator.ForecastNextMonth(
            reference,
            [
                new(new DateOnly(2023, 1, 1), 8, 124),
                new(new DateOnly(2023, 2, 1), 8, 112),
                new(reference, 10, 155)
            ]));

        // February's seasonal rate of 4 bed-days per day is adjusted by January's 25% rise.
        Assert.Equal(new DateOnly(2024, 2, 29), projection.WindowEnd);
        Assert.Equal(145L, projection.DemandBedDays);
        Assert.Equal(290L, projection.CapacityBedDays);
        Assert.Equal(1, projection.SeasonalMonths);
    }

    [Fact]
    public void ForecastNextMonth_RequiresAdmissionsAndCapacityAtTheReferenceMonth()
    {
        var reference = new DateOnly(2026, 12, 1);
        var previous = new MonthlyBedDayObservation(reference.AddMonths(-1), 10, 150);

        Assert.Null(OccupancyCalculator.ForecastNextMonth(reference, [previous]));
        Assert.Null(OccupancyCalculator.ForecastNextMonth(reference, [previous, new(reference, 0, 100)]));
    }

    // ========================================================================
    // RN-06: Alert triggered when current OR 7d forecast is Critical (> 85%)
    // ========================================================================

    [Fact]
    public void ShouldTriggerAlert_ReturnsTrue_WhenCurrentOrForecastIsCritical_PerRn06()
    {
        var normal = new BedOccupancyIndicatorDto(BedTypes.AdultIcu, 70.0, 10, 7, 3, OccupancyStatuses.Normal, "CNES + SIH/SUS", false);
        var attention = new BedOccupancyIndicatorDto(BedTypes.AdultIcu, 82.0, 10, 8, 2, OccupancyStatuses.Attention, "CNES + SIH/SUS", false);
        var critical = new BedOccupancyIndicatorDto(BedTypes.AdultIcu, 90.0, 10, 9, 1, OccupancyStatuses.Critical, "CNES + SIH/SUS", false);

        Assert.True(OccupancyCalculator.ShouldTriggerAlert(critical, attention));
        Assert.True(OccupancyCalculator.ShouldTriggerAlert(attention, critical));
        Assert.True(OccupancyCalculator.ShouldTriggerAlert(critical, critical));
        Assert.False(OccupancyCalculator.ShouldTriggerAlert(normal, attention));
        Assert.False(OccupancyCalculator.ShouldTriggerAlert(attention, attention));
    }

    // ========================================================================
    // RN-07: Eligibility precedes ranking by observed flow, distance and projected pressure
    // ========================================================================

    [Fact]
    public void SelectReceivers_RanksEligibleDestinationsByFlow_AndExplainsMissingHistory()
    {
        ReceiverCandidate Candidate(string id, double distance, int flow, int projectedBeds = 26,
            int capacity = 40, bool hasHistory = true, string region = "42008", string bedType = BedTypes.AdultIcu) =>
            new(id, id, id, region, null, null, distance, flow,
                OccupancyCalculator.BuildIndicator(bedType, 10, 40),
                ProjectForFebruary(projectedBeds, capacity), hasHistory);

        var near = Candidate("420670", 15, 10);
        var far = Candidate("420900", 45, 50);
        var withoutHistory = Candidate("429002", 5, 0, hasHistory: false);
        var candidates = new[]
        {
            near, far, withoutHistory,
            Candidate("429003", 40, 0),
            Candidate("420360", 0, 999),
            Candidate("421930", 2, 999, region: "42009"),
            Candidate("420390", 2, 999, bedType: BedTypes.Clinical),
            Candidate("429004", 2, 999, projectedBeds: 34),
            Candidate("429005", 2, 999, projectedBeds: 1, capacity: 2),
            Candidate("429006", 2, 999) with { ProjectedDemand = null }
        };

        var receivers = OccupancyCalculator.SelectReceivers("420360", "42008", BedTypes.AdultIcu, candidates);

        Assert.Equal(new[] { "420900", "420670", "429002" }, receivers.Select(r => r.MunicipalityId));
        Assert.Equal(7, receivers[0].SafeReceptionCapacity);
        Assert.Equal(50, receivers[0].HistoricalMonthlyFlow);
        Assert.True(receivers[0].HasFlowHistory);
        Assert.False(receivers[2].HasFlowHistory);
        Assert.Contains("Sem histórico de fluxo", receivers[2].RankingReason);

        candidates[0] = near with { HistoricalMonthlyFlow = 60 };
        var reordered = OccupancyCalculator.SelectReceivers("420360", "42008", BedTypes.AdultIcu, candidates);
        Assert.Equal(new[] { "420670", "420900", "429002" }, reordered.Select(r => r.MunicipalityId));
    }

    [Theory]
    [InlineData(2, true, 70.0)]
    [InlineData(8, false, 85.0)]
    [InlineData(9, false, 87.5)]
    public void EvaluateProjectedTransfer_UsesTheMonthlyWindowAndKeepsTheDestinationStrictlyBelow85(
        int quantity, bool feasible, double destinationAfter)
    {
        var origin = ProjectForFebruary(9, 10);
        var destination = ProjectForFebruary(26, 40);

        var evaluation = OccupancyCalculator.EvaluateProjectedTransfer(origin, destination, quantity);
        var window = Assert.IsType<TransferWindowDto>(evaluation.Window);

        Assert.Equal(new DateOnly(2027, 2, 1), window.OriginBefore.WindowStart);
        Assert.Equal(new DateOnly(2027, 2, 28), window.OriginBefore.WindowEnd);
        Assert.Equal(28L * quantity, window.TransferredBedDays);
        Assert.Equal(window.OriginBefore.DemandBedDays + window.DestinationBefore.DemandBedDays,
            window.OriginAfter.DemandBedDays + window.DestinationAfter.DemandBedDays);
        Assert.Equal(origin.CapacityBedDays, window.OriginAfter.CapacityBedDays);
        Assert.Equal(destination.CapacityBedDays, window.DestinationAfter.CapacityBedDays);
        Assert.Equal(destinationAfter, window.DestinationAfter.PressurePercent);
        Assert.True(window.OriginLeavesCritical);
        Assert.Equal(feasible, window.DestinationBelowLimit);
        Assert.Equal(feasible, evaluation.Feasible);
    }

    [Fact]
    public void EvaluateProjectedTransfer_RequiresTwoCompatibleProjectionsAndSufficientOriginDemand()
    {
        var origin = ProjectForFebruary(9, 10);
        var destination = ProjectForFebruary(26, 40);

        Assert.Null(OccupancyCalculator.EvaluateProjectedTransfer(origin, null, 2).Window);
        Assert.Null(OccupancyCalculator.EvaluateProjectedTransfer(origin, destination, 10).Window);
        Assert.Null(OccupancyCalculator.EvaluateProjectedTransfer(
            origin, destination with { WindowStart = destination.WindowStart.AddDays(1) }, 2).Window);
    }

    [Fact]
    public void EvaluateProjectedTransfer_RejectsASecondTransferThatConsumesPreviouslyApprovedHeadroom()
    {
        var origin = ProjectForFebruary(9, 10);
        var destination = ProjectForFebruary(26, 40);
        var first = OccupancyCalculator.EvaluateProjectedTransfer(origin, destination, 4);
        Assert.True(first.Feasible);

        var updatedOrigin = OccupancyCalculator.ApplyProjectedBedAdjustment(origin, -4);
        var updatedDestination = OccupancyCalculator.ApplyProjectedBedAdjustment(destination, 4);
        var second = OccupancyCalculator.EvaluateProjectedTransfer(updatedOrigin, updatedDestination, 4);

        Assert.Equal(75.0, updatedDestination.PressurePercent);
        Assert.False(second.Feasible);
        Assert.Equal(85.0, second.Window!.DestinationAfter.PressurePercent);
    }

    private static BedDayForecastDto ProjectForFebruary(int dailyDemand, int capacity)
    {
        var reference = new DateOnly(2027, 1, 1);
        return OccupancyCalculator.ForecastNextMonth(reference, [new(reference, capacity, dailyDemand * 31)])!;
    }

    // ========================================================================
    // RN-08: Destination MUST stay strictly below 85% after receiving patients
    // ========================================================================

    [Theory]
    [InlineData(26, 40, 7)]  // 33/40 = 82.5% (< 85%), 34/40 = 85.0% (blocked)
    [InlineData(6, 10, 2)]   // 8/10 = 80.0% (< 85%), 9/10 = 90.0% (blocked)
    [InlineData(8, 10, 0)]   // 9/10 = 90.0% (blocked)
    [InlineData(17, 20, 0)]  // already 85.0%
    public void CalculateSafeReceptionCapacity_KeepsDestinationStrictlyBelow85Percent_PerRn08(
        int occupied,
        int total,
        int expectedMaxSafe)
    {
        var capacity = OccupancyCalculator.CalculateSafeReceptionCapacity(occupied, total);

        Assert.Equal(expectedMaxSafe, capacity);
    }

    [Fact]
    public void EvaluateTransfer_AllowsSafeTransfer_AndDropsOriginOutOfCritical_PerRn08()
    {
        var origin = new BedOccupancyIndicatorDto(BedTypes.AdultIcu, 90.0, 10, 9, 1, OccupancyStatuses.Critical, "CNES + SIH/SUS", false);
        var destination = new BedOccupancyIndicatorDto(BedTypes.AdultIcu, 65.0, 40, 26, 14, OccupancyStatuses.Normal, "CNES + SIH/SUS", false);

        var eval = OccupancyCalculator.EvaluateTransfer(origin, destination, bedCount: 2);

        Assert.True(eval.Feasible);
        Assert.Null(eval.BlockReason);
        Assert.Equal(90.0, eval.OriginBefore.OccupancyRate);
        Assert.Equal(70.0, eval.OriginAfter.OccupancyRate);
        Assert.Equal(7, eval.OriginAfter.OccupiedBeds);
        Assert.Equal(OccupancyStatuses.Normal, eval.OriginAfter.Status);
        Assert.Equal(65.0, eval.DestinationBefore.OccupancyRate);
        Assert.Equal(70.0, eval.DestinationAfter.OccupancyRate);
        Assert.Equal(28, eval.DestinationAfter.OccupiedBeds);
        Assert.Equal(OccupancyStatuses.Normal, eval.DestinationAfter.Status);
        Assert.True(eval.OriginAfter.Simulated);
        Assert.True(eval.DestinationAfter.Simulated);
    }

    [Theory]
    [InlineData(8, 85.0)] // Exactly 85.0% -> MUST be blocked (RN-08: strictly below 85%)
    [InlineData(9, 87.5)] // Above 85.0% -> MUST be blocked
    public void EvaluateTransfer_BlocksTransfer_WhenDestinationReachesOrExceeds85Percent_PerRn08(
        int bedsToTransfer,
        double expectedDestRateAfter)
    {
        var origin = new BedOccupancyIndicatorDto(BedTypes.AdultIcu, 90.0, 10, 9, 1, OccupancyStatuses.Critical, "CNES + SIH/SUS", false);
        var destination = new BedOccupancyIndicatorDto(BedTypes.AdultIcu, 65.0, 40, 26, 14, OccupancyStatuses.Normal, "CNES + SIH/SUS", false);

        var eval = OccupancyCalculator.EvaluateTransfer(origin, destination, bedsToTransfer);

        Assert.False(eval.Feasible);
        Assert.False(string.IsNullOrWhiteSpace(eval.BlockReason));
        Assert.Equal(expectedDestRateAfter, eval.DestinationAfter.OccupancyRate);
    }
}
