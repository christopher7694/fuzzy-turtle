using Xunit;

namespace FuzzyTurtle.Lab.Tests;

public sealed class StrategyEvaluationTests
{
    private static RuleExperiment Example => new(100, 0,
    [
        new(10, 10), new(10, 10), new(10, 10), new(10, 12),
        new(12, 15), new(15, 18), new(18, 8), new(8, 5)
    ]);

    [Fact]
    public void SelectsOnTrainingOnlyAndStartsHoldoutFlatWithHistoricalSignals()
    {
        EvaluationSettings settings = new(Example, 6, 2);
        EvaluationResult result = StrategyEvaluation.Evaluate(settings);
        Assert.Equal(["Trend", "Breakout", "Reversion"], result.Training.Select(r => r.Name));
        Assert.Equal([105m, 105m, 100m], result.Training.Select(r => r.Equity));
        Assert.Equal(Rule.Trend, result.Selected);
        Assert.Equal([new RuleTrade(6, Rule.Trend, 1, 18, 1), new RuleTrade(7, Rule.Trend, -1, 8, 1)], result.Holdout.Trades);
        Assert.Equal(88, result.Holdout.Equity);
        Assert.Equal(86, result.BenchmarkEquity);
        Assert.Equal(2, result.Excess);
        Assert.True(result.MeetsThreshold);
        Assert.False(StrategyEvaluation.Evaluate(settings with
        {
            MinimumExcess = 2.01m
        }).MeetsThreshold);

        RuleExperiment changed = Example;
        changed.Bars[6] = new(50, 60);
        changed.Bars[7] = new(60, 70);
        EvaluationResult other = StrategyEvaluation.Evaluate(settings with
        {
            Experiment = changed
        });
        Assert.Equal(result.Selected, other.Selected);
        Assert.Equal(result.Training.Select(r => r.Equity), other.Training.Select(r => r.Equity));
    }

    [Fact]
    public void BenchmarkRespectsReserveAndIncludesItsEntryFee()
    {
        EvaluationSettings settings = new(Example with
        {
            Cash = 24,
            Reserve = 5
        }, 6, 0);
        Assert.Equal(10, StrategyEvaluation.Evaluate(settings).BenchmarkEquity);
        EvaluationResult insufficient = StrategyEvaluation.Evaluate(settings with
        {
            Experiment = Example with
            {
                Cash = 23.99m,
                Reserve = 5
            }
        });
        Assert.Equal(23.99m, insufficient.BenchmarkEquity);
        Assert.Empty(insufficient.Holdout.Trades);
    }

    [Fact]
    public void SelectsTheHighestTrainingEquityWhenItIsNotTheFirstRule()
    {
        RuleExperiment experiment = new(100, 0,
        [
            new(10, 10), new(10, 10), new(10, 10), new(10, 8),
            new(8, 7), new(7, 12), new(12, 12)
        ]);
        EvaluationResult result = StrategyEvaluation.Evaluate(new(experiment, 6, 0));
        Assert.Equal([100m, 100m, 103m], result.Training.Select(r => r.Equity));
        Assert.Equal(Rule.Reversion, result.Selected);
        Assert.Empty(result.Holdout.Trades);
    }

    [Fact]
    public void RejectsInvalidSplitsThresholdsAndObservations()
    {
        Assert.Throws<ArgumentOutOfRangeException>("settings.HoldoutStart", () => StrategyEvaluation.Evaluate(new(Example, 4, 0)));
        Assert.Throws<ArgumentOutOfRangeException>("settings.HoldoutStart", () => StrategyEvaluation.Evaluate(new(Example, 8, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => StrategyEvaluation.Evaluate(new(Example, 6, -1)));
        Assert.Throws<ArgumentNullException>(() => StrategyEvaluation.Evaluate(new(null!, 6, 0)));
        RuleExperiment invalid = Example;
        invalid.Bars[7] = new(0, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => StrategyEvaluation.Evaluate(new(invalid, 6, 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => RuleReplay.Run(Example, [Rule.Trend], "Trend", 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => RuleReplay.Run(Example, [Rule.Trend], "Trend", 8));
        Assert.Throws<ArgumentOutOfRangeException>("experiment.Bars.Length",
            () => RuleReplay.Run(new(100, 0, [new(10, 10)]), [Rule.Trend], "Trend"));
    }

    [Fact]
    public void ReportIncludesTheEvidenceAndLimitations()
    {
        string report = StrategyEvaluation.Render(new(Example, 6, 2));
        Assert.Contains("<p>Holdout starts at zero-based session 6. Trials: 3.", report, StringComparison.Ordinal);
        Assert.Contains("Starting cash: 100 USD. Reserve: 0 USD.", report, StringComparison.Ordinal);
        Assert.Contains("Required excess: 2 USD.", report, StringComparison.Ordinal);
        Assert.Contains("<h2>Training</h2><table><tr><th>Rule</th><th>Ending equity</th><th>Fills</th></tr>", report, StringComparison.Ordinal);
        Assert.Contains("<tr><td>Trend</td><td>105</td><td>1</td></tr>", report, StringComparison.Ordinal);
        Assert.Contains("<tr><td>Breakout</td><td>105</td><td>1</td></tr>", report, StringComparison.Ordinal);
        Assert.Contains("<tr><td>Reversion</td><td>100</td><td>0</td></tr>", report, StringComparison.Ordinal);
        Assert.Contains("</table><h2>Holdout</h2>", report, StringComparison.Ordinal);
        Assert.Contains("Selected: Trend. Ending equity: 88 USD.", report, StringComparison.Ordinal);
        Assert.Contains("Benchmark: 86 USD. Excess: 2 USD.", report, StringComparison.Ordinal);
        Assert.Contains("Meets threshold: True.", report, StringComparison.Ordinal);
        Assert.Contains("Fees: 2 USD. Maximum close drawdown: 12 USD\n", report.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("(12.00%).", report, StringComparison.Ordinal);
        Assert.Contains("The benchmark buys one share at the first holdout open if cash permits, pays the entry fee, ", report, StringComparison.Ordinal);
        Assert.Contains("and marks it at the final close. Both results exclude a final liquidation fee. ", report, StringComparison.Ordinal);
        Assert.Contains("This comparison alone does not establish statistical significance or readiness for deployment.</p></html>", report, StringComparison.Ordinal);
    }

    [Fact]
    public void RendersStrictLocalInputAndWritesANewReport()
    {
        const string json = """
            {"Experiment":{"Cash":100,"Reserve":0,"Bars":[{"Open":10,"Close":10},
            {"Open":10,"Close":10},{"Open":10,"Close":10},{"Open":10,"Close":12},
            {"Open":12,"Close":15},{"Open":15,"Close":18},{"Open":18,"Close":8}]},
            "HoldoutStart":6,"MinimumExcess":0}
            """;
        Assert.Contains("Trials: 3", Program.RenderEvaluation(json), StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => Program.RenderEvaluation("null"));
        string folder = Directory.CreateTempSubdirectory().FullName;
        string input = Path.Combine(folder, "input.json");
        string output = Path.Combine(folder, "report.html");
        try
        {
            File.WriteAllText(input, json);
            Assert.Equal(0, Program.Run(["--evaluate", input, output], TextWriter.Null));
            Assert.Contains("Held-out strategy evaluation", File.ReadAllText(output), StringComparison.Ordinal);
            Assert.Equal(1, Program.Run(["--evaluate", input, output], TextWriter.Null));
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
            Directory.Delete(folder);
        }
    }
}
