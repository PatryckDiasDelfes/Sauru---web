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
    // RN-07: Same health region, same bed type, Normal status only, sorted by distance asc, max 3
    // ========================================================================

    [Fact]
    public void SelectReceivers_FiltersByRegionBedTypeNormalStatus_SortsByDistance_AndLimitsToThree_PerRn07()
    {
        BedOccupancyIndicatorDto Indicator(string bedType, int occ, int tot, string status) =>
            new(bedType, Math.Round(occ * 100.0 / tot, 1), tot, occ, tot - occ, status, "CNES + SIH/SUS", false);

        var candidates = new[]
        {
            // Origin itself (must be excluded)
            new ReceiverCandidate("420360", "420360", "Campos Novos", "42008", "2379767", "Hospital Athanazio", 0.0, 221, Indicator(BedTypes.AdultIcu, 9, 10, OccupancyStatuses.Critical)),
            // Different health region (42009 -> must be excluded even though close & Normal)
            new ReceiverCandidate("421930", "421930", "Videira", "42009", "2302500", "Hospital Divino Salvador", 20.0, 40, Indicator(BedTypes.AdultIcu, 10, 20, OccupancyStatuses.Normal)),
            // Different bed type (clinico -> must be excluded)
            new ReceiverCandidate("420390", "420390", "Capinzal", "42008", "2558000", "Hospital Nossa Senhora", 15.0, 12, Indicator(BedTypes.Clinical, 10, 20, OccupancyStatuses.Normal)),
            // Attention status (80% -> must be excluded; RN-07 requires Normal)
            new ReceiverCandidate("420670", "420670", "Herval d'Oeste", "42008", "2558111", "Hospital Herval", 25.0, 30, Indicator(BedTypes.AdultIcu, 8, 10, OccupancyStatuses.Attention)),
            // Valid #4 (farthest)
            new ReceiverCandidate("429004", "429004", "Município D", "42008", "9000004", "Hospital D", 88.4, 5, Indicator(BedTypes.AdultIcu, 6, 10, OccupancyStatuses.Normal)),
            // Valid #2
            new ReceiverCandidate("429002", "429002", "Município B", "42008", "9000002", "Hospital B", 49.2, 18, Indicator(BedTypes.AdultIcu, 12, 20, OccupancyStatuses.Normal)),
            // Valid #1 (closest — Joaçaba)
            new ReceiverCandidate("420900", "420900", "Joaçaba", "42008", "2560771", "HUST", 37.5, 50, Indicator(BedTypes.AdultIcu, 26, 40, OccupancyStatuses.Normal)),
            // Valid #3
            new ReceiverCandidate("429003", "429003", "Município C", "42008", "9000003", "Hospital C", 61.0, 11, Indicator(BedTypes.AdultIcu, 14, 20, OccupancyStatuses.Normal)),
        };

        var receivers = OccupancyCalculator.SelectReceivers("420360", "42008", BedTypes.AdultIcu, candidates);

        Assert.Equal(3, receivers.Count);
        Assert.Equal("420900", receivers[0].MunicipalityId);
        Assert.Equal(37.5, receivers[0].DistanceKm);
        Assert.Equal(7, receivers[0].SafeReceptionCapacity); // 26+7=33/40=82.5% (<85%), 34/40=85% (blocked)

        Assert.Equal("429002", receivers[1].MunicipalityId);
        Assert.Equal(49.2, receivers[1].DistanceKm);

        Assert.Equal("429003", receivers[2].MunicipalityId);
        Assert.Equal(61.0, receivers[2].DistanceKm);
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
