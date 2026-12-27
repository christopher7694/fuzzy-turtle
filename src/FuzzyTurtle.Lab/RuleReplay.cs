using System.Text;
using static System.FormattableString;

namespace FuzzyTurtle.Lab;

internal enum Rule
{
    Trend,
    Breakout,
    Reversion
}

internal sealed record Bar(decimal Open, decimal Close);

internal sealed record RuleExperiment(decimal Cash, decimal Reserve, Bar[] Bars);

internal sealed record RuleTrade(int Session, Rule Rule, int Shares, decimal Price, decimal Fee);

internal sealed record RuleStep(int Session, Rule Rule, bool Target, string Outcome, decimal Cash);

internal sealed record RuleRun(string Name, decimal Cash, decimal Equity, List<RuleTrade> Trades,
    List<RuleStep> Steps, List<EquityPoint> EquityPath)
{
    internal decimal Fees => Trades.Sum(t => t.Fee);
    internal Drawdown Drawdown => EquityMetrics.MaxDrawdown(EquityPath);
}

internal static class RuleReplay
{
    // Index is the completed session. Breakout compares against three earlier closes.
    internal static bool Target(Rule rule, IReadOnlyList<Bar> bars, int index, bool held)
    {
        if (index < 3)
        {
            return false;
        }

        decimal close = bars[index].Close;
        decimal average = (close + bars[index - 1].Close + bars[index - 2].Close) / 3;
        decimal high = Math.Max(bars[index - 1].Close, Math.Max(bars[index - 2].Close, bars[index - 3].Close));
        decimal low = Math.Min(bars[index - 1].Close, Math.Min(bars[index - 2].Close, bars[index - 3].Close));
        return rule switch
        {
            Rule.Trend => close > average,
            Rule.Breakout => held ? close >= low : close > high,
            Rule.Reversion => close < average,
            _ => throw new ArgumentOutOfRangeException(nameof(rule))
        };
    }

    internal static RuleRun Run(RuleExperiment experiment, Rule[] rules, string name, int firstSession = 4)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(experiment.Reserve);
        ArgumentOutOfRangeException.ThrowIfLessThan(experiment.Cash, experiment.Reserve);
        ArgumentOutOfRangeException.ThrowIfLessThan(experiment.Bars.Length, 5);
        ArgumentOutOfRangeException.ThrowIfLessThan(firstSession, 4);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(firstSession, experiment.Bars.Length);
        foreach (Bar bar in experiment.Bars)
        {
            ArgumentNullException.ThrowIfNull(bar);
            ArgumentOutOfRangeException.ThrowIfLessThan(bar.Open, CashBook.Fee);
            ArgumentOutOfRangeException.ThrowIfLessThan(bar.Close, CashBook.Fee);
        }

        HashSet<Rule> holdings = [];
        List<RuleTrade> trades = [];
        List<RuleStep> steps = [];
        decimal cash = experiment.Cash;
        List<EquityPoint> equityPath = [new(firstSession - 1, cash)];
        for (int day = firstSession; day < experiment.Bars.Length; day++)
        {
            decimal open = experiment.Bars[day].Open;
            bool[] targets = [.. rules.Select(r => Target(r, experiment.Bars, day - 1, holdings.Contains(r)))];
            // Release cash from exits before considering new entries.
            for (int i = 0; i < rules.Length; i++)
            {
                Rule rule = rules[i];
                if (!targets[i] && holdings.Remove(rule))
                {
                    cash += open - CashBook.Fee;
                    trades.Add(new RuleTrade(day, rule, -1, open, CashBook.Fee));
                    steps.Add(new RuleStep(day, rule, false, "Sell", cash));
                }
            }

            for (int i = 0; i < rules.Length; i++)
            {
                Rule rule = rules[i];
                if (!targets[i])
                {
                    continue;
                }

                if (holdings.Contains(rule))
                {
                    steps.Add(new RuleStep(day, rule, true, "Hold", cash));
                }
                else if (cash - experiment.Reserve < open + CashBook.Fee)
                {
                    steps.Add(new RuleStep(day, rule, true, "Insufficient cash", cash));
                }
                else
                {
                    cash -= open + CashBook.Fee;
                    holdings.Add(rule);
                    trades.Add(new RuleTrade(day, rule, 1, open, CashBook.Fee));
                    steps.Add(new RuleStep(day, rule, true, "Buy", cash));
                }
            }

            equityPath.Add(new EquityPoint(day, cash + holdings.Count * experiment.Bars[day].Close));
        }

        return new RuleRun(name, cash, equityPath[^1].Equity, trades, steps, equityPath);
    }

    internal static string Render(RuleExperiment experiment)
    {
        Rule[] rules = [Rule.Trend, Rule.Breakout, Rule.Reversion];
        List<RuleRun> runs = [.. rules.Select(rule => Run(experiment, [rule], rule.ToString()))];
        runs.Add(Run(experiment, rules, "Combined"));
        StringBuilder html = new("""
            <!doctype html><html lang="en"><meta charset="utf-8"><title>Strategy replay</title>
            <style>body{font:16px/1.5 system-ui;max-width:950px;margin:40px auto;padding:16px;color:#17383b}
            table{border-collapse:collapse;width:100%}td,th{padding:8px;border-bottom:1px solid #ccd9d4;text-align:right}
            th{background:#e4efea}td:first-child,th:first-child{text-align:left}section{margin:32px 0}summary{cursor:pointer}</style>
            <h1>Trend, breakout and mean reversion</h1>
            <p>Synthetic daily observations. Each run starts with the same cash and reserve. One share per rule.
            Signals use completed closes and trade at the next open. Each fill costs 1 USD.</p>
            <p>Trend holds above the three-close average. Breakout enters above the previous
            three closes and exits below their minimum. Reversion holds below the three-close average.
            Exits precede entries. Entries follow the order Trend, Breakout, Reversion.</p>
            <p>Equity is marked at each close. Drawdown uses the starting cash and running close peak.
            Intraday moves and final liquidation costs are excluded.</p>
            <table><tr><th>Run</th><th>Cash</th><th>Equity</th><th>Gain</th><th>Fills</th><th>Fees</th><th>Max drawdown</th></tr>
            """);
        foreach (RuleRun run in runs)
        {
            Drawdown drawdown = run.Drawdown;
            html.Append(Invariant($"<tr><td>{run.Name}</td><td>{run.Cash}</td><td>{run.Equity}</td><td>{run.Equity - experiment.Cash}</td><td>{run.Trades.Count}</td><td>{run.Fees}</td><td>{drawdown.Amount} ({drawdown.Fraction * 100:0.00}%)</td></tr>"));
        }

        html.Append("</table>");
        foreach (RuleRun run in runs)
        {
            html.Append(Invariant($"<section><h2>{run.Name}</h2><details><summary>Decisions and fills</summary><table><tr><th>Session</th><th>Rule</th><th>Action</th><th>Cash</th></tr>"));
            foreach (RuleStep step in run.Steps)
            {
                html.Append(Invariant($"<tr><td>{step.Session}</td><td>{step.Rule}</td><td>{step.Outcome}</td><td>{step.Cash}</td></tr>"));
            }

            html.Append("</table><h3>Executions</h3><table><tr><th>Session</th><th>Rule</th><th>Shares</th><th>Price</th><th>Fee</th></tr>");
            foreach (RuleTrade trade in run.Trades)
            {
                html.Append(Invariant($"<tr><td>{trade.Session}</td><td>{trade.Rule}</td><td>{trade.Shares}</td><td>{trade.Price}</td><td>{trade.Fee}</td></tr>"));
            }

            html.Append("</table><h3>Close-marked equity</h3><table><tr><th>Session</th><th>Equity</th></tr>");
            foreach (EquityPoint point in run.EquityPath)
            {
                html.Append(Invariant($"<tr><td>{point.Session}</td><td>{point.Equity}</td></tr>"));
            }

            html.Append("</table></details></section>");
        }

        return html.Append("</html>").ToString();
    }
}
