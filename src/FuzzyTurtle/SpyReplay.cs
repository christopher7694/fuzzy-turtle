namespace FuzzyTurtle;

internal static class SpyReplay
{
    internal static void Run(TextReader input, TextWriter output, DateOnly? firstDate = null, bool compare = false)
    {
        List<Bar> bars = [];
        DateTimeOffset earliest = DateTimeOffset.MinValue;
        while (input.ReadLine() is string line)
        {
            Bar bar = SpyCsv.Parse(line);
            if (bar.Start < earliest)
            {
                throw new FormatException("Bars overlap or are out of order.");
            }

            bars.Add(bar);
            earliest = bar.End;
        }

        int split = firstDate is DateOnly date
            ? bars.FindIndex(bar => DateOnly.FromDateTime(bar.Start.UtcDateTime) >= date)
            : bars.Count / 2;
        ArgumentOutOfRangeException.ThrowIfNegative(split);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(split, bars.Count);
        output.WriteLine(FormattableString.Invariant($"Dry run: {split} warm-up bars, {bars.Count - split} replay bars"));
        IEnumerable<Bar> history = bars.Take(split);
        IEnumerable<Bar> replay = bars.Skip(split);
        if (!compare)
        {
            RunTrial(new(history), replay, output);
            return;
        }

        foreach ((int fast, int slow) in new[] { (5, 13), (9, 21), (12, 26) })
        {
            output.WriteLine(FormattableString.Invariant($"EMA {fast}/{slow}"));
            RunTrial(new(history, fast, slow), replay, output);
        }
    }

    private static void RunTrial(EmaCrossoverStrategy strategy, IEnumerable<Bar> replay, TextWriter output)
    {
        MarketOrderIntent? pending = null;
        int shares = 0;
        decimal cash = 0;
        decimal fees = 0;
        decimal equity = 0;
        decimal peak = 0;
        decimal maximumDrawdown = 0;
        decimal referencePeak = 0;
        foreach (Bar bar in replay)
        {
            if (pending is not null)
            {
                bool selling = int.IsNegative(pending.Shares);
                decimal price = Math.Clamp(bar.Open!.Value + (selling ? -0.01m : 0.01m), bar.Low!.Value, bar.High!.Value);
                decimal cost = pending.Shares * price;
                decimal fee = selling ? EstimateSaleFee(-cost, -pending.Shares) : 0m;
                cash -= cost + fee;
                fees += fee;
                shares += pending.Shares;
                output.WriteLine(FormattableString.Invariant(
                    $"{bar.Start:O} fill {pending.Shares} {pending.Symbol} at {price} fee {fee:F2}"));
            }

            EmaDecision? decision = strategy.Update(bar, shares > 0);
            pending = decision?.Order;
            if (decision is not null)
            {
                output.WriteLine(FormattableString.Invariant(
                    $"{bar.End:O} market {decision.Order.Shares} {bar.Symbol} close {bar.Close} EMA {decision.Fast:F6}/{decision.Slow:F6}"));
            }

            equity = cash + (shares * bar.Close!.Value);
            peak = Math.Max(peak, equity);
            decimal drawdown = peak - equity;
            if (drawdown > maximumDrawdown)
            {
                maximumDrawdown = drawdown;
                referencePeak = peak;
            }

            output.WriteLine(FormattableString.Invariant(
                $"{bar.End:O} equity {equity:F2} drawdown {drawdown:F2}"));
        }

        output.WriteLine(FormattableString.Invariant(
            $"Maximum drawdown {maximumDrawdown:F2} from equity peak {referencePeak:F2}"));
        output.WriteLine(FormattableString.Invariant(
            $"Shares {shares}, pending {pending?.Shares ?? 0}, estimated fees {fees:F2}, net P&L {equity:F2}"));
    }

    // 2026 Section 31 and FINRA activity fee estimates for ten-share sales.
    private static decimal EstimateSaleFee(decimal proceeds, int quantity)
    {
        return Math.Ceiling(((proceeds * 0.0000206m) + (quantity * 0.000195m)) * 100m) / 100m;
    }
}
