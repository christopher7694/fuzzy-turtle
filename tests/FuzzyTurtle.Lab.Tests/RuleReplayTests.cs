using System.Text.Json;
using Xunit;

namespace FuzzyTurtle.Lab.Tests;

public sealed class RuleReplayTests
{
    [Fact]
    public void ReportIncludesEachRuleAndTheCombinedRunInPriorityOrder()
    {
        string report = RuleReplay.Render(new(25, 5, Bars));
        int trend = report.IndexOf("<td>Trend</td>", StringComparison.Ordinal);
        int breakout = report.IndexOf("<td>Breakout</td>", StringComparison.Ordinal);
        int reversion = report.IndexOf("<td>Reversion</td>", StringComparison.Ordinal);
        int combined = report.IndexOf("<td>Combined</td>", StringComparison.Ordinal);
        Assert.True(trend >= 0 && trend < breakout && breakout < reversion && reversion < combined);
    }

    private static readonly Bar[] Bars =
    [
        new(10, 10), new(10, 10), new(10, 10), new(10, 12),
        new(13, 13), new(14, 9), new(8, 8), new(11, 11), new(12, 12)
    ];

    [Fact]
    public void SignalsUseCompletedClosesAndBreakoutHasAnEntryAndExitBoundary()
    {
        foreach (Rule rule in Enum.GetValues<Rule>())
        {
            Assert.False(RuleReplay.Target(rule, Bars, 2, false));
        }

        Assert.True(RuleReplay.Target(Rule.Trend, Bars, 3, false));
        Assert.True(RuleReplay.Target(Rule.Breakout, Bars, 3, false));
        Assert.False(RuleReplay.Target(Rule.Reversion, Bars, 3, false));
        Assert.True(RuleReplay.Target(Rule.Breakout, Bars, 4, true));
        Assert.False(RuleReplay.Target(Rule.Breakout, Bars, 5, true));
        Assert.True(RuleReplay.Target(Rule.Reversion, Bars, 5, true));
        Assert.False(RuleReplay.Target(Rule.Trend, Bars, 5, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => RuleReplay.Target((Rule)99, Bars, 3, false));
        Bar[] flat = [new(10, 10), new(10, 10), new(10, 10), new(10, 10)];
        Assert.False(RuleReplay.Target(Rule.Breakout, flat, 3, false));
        Assert.True(RuleReplay.Target(Rule.Breakout, flat, 3, true));
        Assert.False(RuleReplay.Target(Rule.Reversion, flat, 3, false));
        Assert.False(RuleReplay.Target(Rule.Trend, flat, 3, false));
    }

    [Fact]
    public void SharedCashFundsInOrderAndSellsBeforeBuying()
    {
        RuleExperiment experiment = new(25, 5, Bars);
        RuleRun run = RuleReplay.Run(experiment, [Rule.Trend, Rule.Breakout, Rule.Reversion], "Combined");
        Assert.Equal(
            [new RuleTrade(4, Rule.Trend, 1, 13, 1),
             new RuleTrade(6, Rule.Trend, -1, 8, 1),
             new RuleTrade(6, Rule.Reversion, 1, 8, 1),
             new RuleTrade(8, Rule.Reversion, -1, 12, 1),
             new RuleTrade(8, Rule.Trend, 1, 12, 1)], run.Trades);
        Assert.Contains(run.Steps, s => s.Rule == Rule.Breakout && s.Outcome == "Insufficient cash");
        Assert.Contains(new RuleStep(5, Rule.Trend, true, "Hold", 11), run.Steps);
        Assert.Contains(new RuleStep(6, Rule.Trend, false, "Sell", 18), run.Steps);
        Assert.Equal(7, run.Cash);
        Assert.Equal(19, run.Equity);
        Assert.Equal(run.Cash, experiment.Cash - run.Trades.Sum(t => t.Shares * t.Price + t.Fee));
    }

    [Fact]
    public void BreakoutEntersAndExitsOnTheFollowingOpen()
    {
        RuleRun run = RuleReplay.Run(new(100, 0, Bars), [Rule.Breakout], "Breakout");
        Assert.Equal([new RuleTrade(4, Rule.Breakout, 1, 13, 1),
            new RuleTrade(6, Rule.Breakout, -1, 8, 1)], run.Trades);
        Assert.Equal(93, run.Equity);
    }

    [Fact]
    public void BreakoutUsesTheLowestOfAllThreePriorClosesForItsExit()
    {
        Bar[] a = [new(20, 20), new(10, 10), new(15, 15), new(12, 12)];
        Bar[] b = [new(20, 20), new(15, 15), new(10, 10), new(12, 12)];
        Assert.True(RuleReplay.Target(Rule.Breakout, a, 3, true));
        Assert.True(RuleReplay.Target(Rule.Breakout, b, 3, true));
    }

    [Fact]
    public void SignalsRespectEqualityAndTheOldestObservation()
    {
        Bar[] rising = [new(10, 10), new(10, 11), new(10, 12), new(10, 13)];
        Assert.False(RuleReplay.Target(Rule.Trend, rising, 0, false));
        Assert.True(RuleReplay.Target(Rule.Breakout, rising, 3, false));
        Assert.True(RuleReplay.Target(Rule.Trend, rising, 3, false));
        Assert.False(RuleReplay.Target(Rule.Reversion, rising, 3, false));
        Bar[] falling = [new(10, 14), new(10, 13), new(10, 12), new(10, 11)];
        Assert.True(RuleReplay.Target(Rule.Reversion, falling, 3, false));
        Assert.False(RuleReplay.Target(Rule.Breakout, falling, 3, true));
    }

    [Fact]
    public void UnfundedAndHeldSignalsHaveDistinctTraceEntries()
    {
        RuleExperiment experiment = new(25, 5, Bars);
        RuleRun run = RuleReplay.Run(experiment, [Rule.Trend, Rule.Breakout, Rule.Reversion], "Combined");
        Assert.Equal(new RuleStep(4, Rule.Breakout, true, "Insufficient cash", 11), run.Steps.Single(
            s => s.Session == 4 && s.Rule == Rule.Breakout));
        Assert.Contains(new RuleStep(5, Rule.Trend, true, "Hold", 11), run.Steps);
        Assert.Contains(new RuleStep(6, Rule.Trend, false, "Sell", 18), run.Steps);
    }

    [Fact]
    public void EntryRequiresTheFeeAndAllowsAnExactCashMatch()
    {
        Rule[] rules = [Rule.Trend];
        RuleRun exact = RuleReplay.Run(new(19, 5, Bars[..5]), rules, "Exact");
        Assert.Equal(new RuleStep(4, Rule.Trend, true, "Buy", 5), exact.Steps[0]);
        RuleRun shortfall = RuleReplay.Run(new(18, 5, Bars[..5]), rules, "Short");
        Assert.Equal(new RuleStep(4, Rule.Trend, true, "Insufficient cash", 18), shortfall.Steps[0]);
        Assert.Empty(shortfall.Trades);
    }

    [Fact]
    public void ReportIncludesEveryRunDecisionAndExecution()
    {
        string json = """{"Cash":19,"Reserve":5,"Bars":[{"Open":10,"Close":10},{"Open":10,"Close":10},{"Open":10,"Close":10},{"Open":10,"Close":12},{"Open":13,"Close":13}]}""";
        string html = Program.RenderRules(json);
        Assert.Contains("<td>Trend</td><td>5</td><td>18</td><td>-1</td><td>1</td>", html, StringComparison.Ordinal);
        Assert.Contains("<td>Breakout</td><td>5</td><td>18</td><td>-1</td><td>1</td>", html, StringComparison.Ordinal);
        Assert.Contains("<td>Reversion</td><td>19</td><td>19</td><td>0</td><td>0</td>", html, StringComparison.Ordinal);
        Assert.Contains("<td>Combined</td><td>5</td><td>18</td><td>-1</td><td>1</td>", html, StringComparison.Ordinal);
        Assert.Contains("<section><h2>Combined</h2><details><summary>Decisions and fills</summary>", html, StringComparison.Ordinal);
        Assert.Contains("<tr><td>4</td><td>Trend</td><td>Buy</td><td>5</td></tr>", html, StringComparison.Ordinal);
        Assert.Contains("<tr><td>4</td><td>Breakout</td><td>Insufficient cash</td><td>5</td></tr>", html, StringComparison.Ordinal);
        Assert.Contains("</table><h3>Executions</h3>", html, StringComparison.Ordinal);
        Assert.Contains("</tr></table><section><h2>Trend</h2>", html, StringComparison.Ordinal);
        Assert.Contains("</table></details></section></html>", html, StringComparison.Ordinal);
        Assert.Contains("<tr><td>4</td><td>Trend</td><td>1</td><td>13</td><td>1</td></tr>", html, StringComparison.Ordinal);
        Assert.EndsWith("</html>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void LaterClosesCannotChangeEarlierTrades()
    {
        RuleExperiment original = new(100, 0, Bars);
        Bar[] changed = [.. Bars];
        changed[^1] = changed[^1] with
        {
            Close = 100
        };
        Rule[] rules = [Rule.Trend, Rule.Breakout, Rule.Reversion];
        RuleRun a = RuleReplay.Run(original, rules, "A");
        RuleRun b = RuleReplay.Run(original with
        {
            Bars = changed
        }, rules, "B");
        Assert.Equal(a.Trades, b.Trades);
        Assert.Equal(88, b.Equity - a.Equity);
        Assert.Contains("Combined", Program.RenderRules("""{"Cash":100,"Reserve":0,"Bars":[{"Open":10,"Close":10},{"Open":10,"Close":10},{"Open":10,"Close":10},{"Open":10,"Close":12},{"Open":13,"Close":13}]}"""), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsInvalidExperimentsAndRunsFromLocalFiles()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RuleReplay.Run(new(10, -1, Bars), [], ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => RuleReplay.Run(new(1, 2, Bars), [], ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => RuleReplay.Run(new(10, 0, []), [], ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => RuleReplay.Run(new(10, 0, [new(0, 1), .. Bars]), [], ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => RuleReplay.Run(new(10, 0, [new(1, 0), .. Bars]), [], ""));
        Assert.Throws<ArgumentNullException>(() => RuleReplay.Run(new(10, 0, [null!, .. Bars]), [], ""));
        Assert.Throws<ArgumentNullException>(() => Program.RenderRules("null"));
        Assert.Throws<JsonException>(() => Program.RenderRules("{}"));
        string folder = Directory.CreateTempSubdirectory().FullName;
        string input = Path.Combine(folder, "rules.json");
        string output = Path.Combine(folder, "report.html");
        try
        {
            File.WriteAllText(input, """{"Cash":100,"Reserve":0,"Bars":[{"Open":10,"Close":10},{"Open":10,"Close":10},{"Open":10,"Close":10},{"Open":10,"Close":12},{"Open":13,"Close":13}]}""");
            Assert.Equal(0, Program.Run(["--rules", input, output], TextWriter.Null));
            Assert.Contains("Trend, breakout and mean reversion", File.ReadAllText(output), StringComparison.Ordinal);
            Assert.Equal(1, Program.Run(["--rules", input, output], TextWriter.Null));
        }
        finally
        {
            File.Delete(input);
            File.Delete(output);
            Directory.Delete(folder);
        }
    }
}
