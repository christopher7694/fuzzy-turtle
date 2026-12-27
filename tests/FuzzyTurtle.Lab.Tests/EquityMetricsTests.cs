using Xunit;

namespace FuzzyTurtle.Lab.Tests;

public sealed class EquityMetricsTests
{
    [Fact]
    public void MeasuresPeakToTroughInMoneyAndPercentIndependently()
    {
        Assert.Equal(new Drawdown(0, 0), EquityMetrics.MaxDrawdown([new(0, 0), new(1, 0)]));
        Assert.Equal(new Drawdown(0, 0), EquityMetrics.MaxDrawdown([new(0, 100), new(1, 120)]));
        Assert.Equal(new Drawdown(60, 0.5m), EquityMetrics.MaxDrawdown(
            [new(0, 100), new(1, 50), new(2, 200), new(3, 140)]));
        Assert.Equal(new Drawdown(5, 0.5m), EquityMetrics.MaxDrawdown([new(0, 0), new(1, 10), new(2, 5)]));
        Assert.Throws<ArgumentOutOfRangeException>("path.Count", () => EquityMetrics.MaxDrawdown([]));
    }

    [Fact]
    public void ReplayRecordsStartingCashCloseMarksAndAllFillFees()
    {
        RuleExperiment experiment = new(25, 5,
        [
            new(10, 10), new(10, 10), new(10, 10), new(10, 12),
            new(13, 13), new(14, 9), new(8, 8), new(11, 11), new(12, 12)
        ]);
        RuleRun run = RuleReplay.Run(experiment, [Rule.Trend, Rule.Breakout, Rule.Reversion], "Combined");
        Assert.Equal([new EquityPoint(3, 25), new(4, 24), new(5, 20), new(6, 17), new(7, 20), new(8, 19)], run.EquityPath);
        Assert.Equal(5, run.Fees);
        Assert.Equal(new Drawdown(8, 0.32m), run.Drawdown);
        Assert.Equal(run.Equity, run.EquityPath[^1].Equity);
        Assert.Equal(experiment.Cash - run.Trades.Sum(t => t.Shares * t.Price + t.Fee), run.Cash);
        string report = RuleReplay.Render(experiment);
        Assert.Contains("<th>Fees</th><th>Max drawdown</th>", report, StringComparison.Ordinal);
        Assert.Contains("<td>5</td><td>8 (32.00%)</td>", report, StringComparison.Ordinal);
        Assert.Contains("<h3>Close-marked equity</h3>", report, StringComparison.Ordinal);
        Assert.Contains("<tr><td>3</td><td>25</td></tr>", report, StringComparison.Ordinal);
        Assert.Contains("<tr><td>8</td><td>19</td></tr>", report, StringComparison.Ordinal);
    }
}
