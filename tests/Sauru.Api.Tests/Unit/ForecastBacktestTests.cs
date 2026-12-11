using Sauru.Api.Services;
using Xunit.Abstractions;

namespace Sauru.Api.Tests.Unit;

public class ForecastBacktestTests(ITestOutputHelper output)
{
    [Fact]
    public void ForecastNextMonth_ReducesErrorAndMissedPeaksOnSyntheticSeasonalGrowth()
    {
        var firstMonth = new DateOnly(2021, 1, 1);
        var observations = Enumerable.Range(0, 60).Select(offset =>
        {
            var month = firstMonth.AddMonths(offset);
            var seasonalDemandPerDay = month.Month is >= 6 and <= 8 ? 6.8 : 3.0;
            var dailyDemand = seasonalDemandPerDay + (month.Year - firstMonth.Year);
            return new MonthlyBedDayObservation(month, 10, dailyDemand * DaysInMonth(month));
        }).ToArray();

        var comparisons = new List<(bool Critical, bool ProjectedCritical, bool SeasonalCritical,
            long ProjectedError, long SeasonalError)>();
        for (var targetIndex = 24; targetIndex < observations.Length; targetIndex++)
        {
            var history = observations[..targetIndex];
            var actual = observations[targetIndex];
            var reference = history[^1];
            var forecast = OccupancyCalculator.ForecastNextMonth(reference.Month, history);
            Assert.NotNull(forecast);
            Assert.Equal(actual.Month, forecast.WindowStart);

            var targetDays = DaysInMonth(actual.Month);
            var observedBedDays = RoundBedDays(actual.EstimatedBedDays);
            var seasonalRate = history
                .Where(month => month.Month.Month == actual.Month.Month && month.Month.Year >= actual.Month.Year - 3)
                .Average(month => month.EstimatedBedDays / DaysInMonth(month.Month));
            var seasonalBedDays = RoundBedDays(seasonalRate * targetDays);
            var capacity = (long)reference.ReferenceBeds * targetDays;

            comparisons.Add((
                IsCritical(observedBedDays, capacity),
                IsCritical(forecast.DemandBedDays, capacity),
                IsCritical(seasonalBedDays, capacity),
                Math.Abs(forecast.DemandBedDays - observedBedDays),
                Math.Abs(seasonalBedDays - observedBedDays)));
        }

        var projectedError = comparisons.Average(c => c.ProjectedError);
        var seasonalError = comparisons.Average(c => c.SeasonalError);
        var missedProjectedPeaks = comparisons.Count(c => c.Critical && !c.ProjectedCritical);
        var missedSeasonalPeaks = comparisons.Count(c => c.Critical && !c.SeasonalCritical);

        output.WriteLine($"Janelas sintéticas avaliadas: {comparisons.Count}");
        output.WriteLine($"Erro absoluto médio em leitos-dia: {projectedError:F2} contra {seasonalError:F2}");
        output.WriteLine($"Picos críticos perdidos: {missedProjectedPeaks} contra {missedSeasonalPeaks}");

        Assert.Equal(36, comparisons.Count);
        Assert.Equal(9, comparisons.Count(c => c.Critical));
        Assert.True(projectedError < seasonalError);
        Assert.True(missedProjectedPeaks < missedSeasonalPeaks);
    }

    [Fact]
    public void ForecastNextMonth_DoesNotUseDemandOrCapacityAfterTheReferenceMonth()
    {
        var reference = new DateOnly(2026, 12, 1);
        MonthlyBedDayObservation[] history =
        [
            new(new DateOnly(2026, 1, 1), 12, 180),
            new(reference, 10, 240)
        ];
        var forecast = OccupancyCalculator.ForecastNextMonth(reference, history);
        var withFutureData = OccupancyCalculator.ForecastNextMonth(
            reference, [.. history, new(reference.AddMonths(1), 99, 9000)]);

        Assert.NotNull(forecast);
        Assert.Equal(new DateOnly(2027, 1, 1), forecast.WindowStart);
        Assert.Equal(310L, forecast.CapacityBedDays);
        Assert.Equal(forecast, withFutureData);
    }

    private static int DaysInMonth(DateOnly month) => DateTime.DaysInMonth(month.Year, month.Month);

    private static long RoundBedDays(double demand) => (long)Math.Round(demand, MidpointRounding.AwayFromZero);

    private static bool IsCritical(long demand, long capacity) =>
        100.0 * demand / capacity > OccupancyCalculator.CriticalThreshold;
}
