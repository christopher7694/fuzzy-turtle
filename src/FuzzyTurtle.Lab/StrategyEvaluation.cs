using System.Text;
using static System.FormattableString;

namespace FuzzyTurtle.Lab;

internal sealed record EvaluationSettings(RuleExperiment Experiment, int HoldoutStart, decimal MinimumExcess);

internal sealed record EvaluationResult(RuleRun[] Training, Rule Selected, RuleRun Holdout,
    decimal BenchmarkEquity, decimal Excess, bool MeetsThreshold);

internal static class StrategyEvaluation
{
    internal static EvaluationResult Evaluate(EvaluationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings.Experiment);
        ArgumentOutOfRangeException.ThrowIfNegative(settings.MinimumExcess);
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.HoldoutStart, 5);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(settings.HoldoutStart, settings.Experiment.Bars.Length);
        RuleExperiment training = settings.Experiment with
        {
            Bars = settings.Experiment.Bars[..settings.HoldoutStart]
        };
        Rule[] rules = [Rule.Trend, Rule.Breakout, Rule.Reversion];
        RuleRun[] runs = [.. rules.Select(rule => RuleReplay.Run(training, [rule], rule.ToString()))];
        // Stable ordering breaks equal training results in the declared rule order.
        int best = 0;
        for (int i = 1; i < runs.Length; i++)
        {
            if (runs[i].Equity > runs[best].Equity)
            {
                best = i;
            }
        }
        Rule selected = rules[best];
        RuleRun holdout = RuleReplay.Run(settings.Experiment, [selected], selected.ToString(), settings.HoldoutStart);
        decimal open = settings.Experiment.Bars[settings.HoldoutStart].Open;
        decimal benchmark = settings.Experiment.Cash - settings.Experiment.Reserve >= open + CashBook.Fee
            ? settings.Experiment.Cash - open - CashBook.Fee + settings.Experiment.Bars[^1].Close
            : settings.Experiment.Cash;
        decimal excess = holdout.Equity - benchmark;
        return new EvaluationResult(runs, selected, holdout, benchmark, excess, excess >= settings.MinimumExcess);
    }

    internal static string Render(EvaluationSettings settings)
    {
        EvaluationResult result = Evaluate(settings);
        StringBuilder html = new("""
            <!doctype html><html lang="en"><meta charset="utf-8"><title>Held-out evaluation</title>
            <style>body{font:16px/1.5 system-ui;max-width:850px;margin:32px auto;padding:16px;color:#17383b}
            table{border-collapse:collapse;width:100%}td,th{padding:8px;border-bottom:1px solid #ccd9d4;text-align:right}
            td:first-child,th:first-child{text-align:left}th{background:#e4efea}</style>
            <h1>Held-out strategy evaluation</h1>
            <p>Three fixed synthetic rules compete on training equity. The selected rule starts the holdout flat.
            Earlier closes are available for signals. Trades execute at the next open with a 1 USD fee per fill.</p>
            """);
        html.Append(Invariant($"""
            <p>Holdout starts at zero-based session {settings.HoldoutStart}. Trials: {result.Training.Length}.
            Starting cash: {settings.Experiment.Cash} USD. Reserve: {settings.Experiment.Reserve} USD.
            Required excess: {settings.MinimumExcess} USD.</p>
            """));
        html.Append("<h2>Training</h2><table><tr><th>Rule</th><th>Ending equity</th><th>Fills</th></tr>");
        foreach (RuleRun run in result.Training)
        {
            html.Append(Invariant($"<tr><td>{run.Name}</td><td>{run.Equity}</td><td>{run.Trades.Count}</td></tr>"));
        }

        html.Append("</table><h2>Holdout</h2>");
        Drawdown drawdown = result.Holdout.Drawdown;
        html.Append(Invariant($"""
            <p>Selected: {result.Selected}. Ending equity: {result.Holdout.Equity} USD.
            Benchmark: {result.BenchmarkEquity} USD. Excess: {result.Excess} USD.
            Meets threshold: {result.MeetsThreshold}.</p>
            <p>Fees: {result.Holdout.Fees} USD. Maximum close drawdown: {drawdown.Amount} USD
            ({drawdown.Fraction * 100:0.00}%).</p>
            """));
        html.Append("<p>The benchmark buys one share at the first holdout open if cash permits, pays the entry fee, " +
            "and marks it at the final close. Both results exclude a final liquidation fee. " +
            "This comparison alone does not establish statistical significance or readiness for deployment.</p></html>");
        return html.ToString();
    }
}
