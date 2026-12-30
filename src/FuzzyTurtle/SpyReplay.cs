using System.Globalization;

namespace FuzzyTurtle;

internal static class SpyReplay
{
    internal static void Run(TextReader input, TextWriter output)
    {
        List<Bar> bars = [];
        DateTimeOffset earliest = DateTimeOffset.MinValue;
        while (input.ReadLine() is string line)
        {
            Bar bar = Parse(line);
            if (bar.Start < earliest)
            {
                throw new FormatException("Bars overlap or are out of order.");
            }

            bars.Add(bar);
            earliest = bar.End;
        }

        ArgumentOutOfRangeException.ThrowIfZero(bars.Count);
        int split = bars.Count / 2;
        EmaCrossoverStrategy strategy = new(bars.Take(split));
        MarketOrderIntent? pending = null;
        int shares = 0;
        decimal cash = 0;
        decimal fees = 0;
        output.WriteLine(FormattableString.Invariant($"Dry run: {split} warm-up bars, {bars.Count - split} replay bars"));
        foreach (Bar bar in bars.Skip(split))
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
        }

        decimal net = cash + (shares * bars[^1].Close!.Value);
        output.WriteLine(FormattableString.Invariant(
            $"Shares {shares}, pending {pending?.Shares ?? 0}, estimated fees {fees:F2}, net P&L {net:F2}"));
    }

    // 2026 Section 31 and FINRA activity fee estimates for ten-share sales.
    private static decimal EstimateSaleFee(decimal proceeds, int quantity)
    {
        return Math.Ceiling(((proceeds * 0.0000206m) + (quantity * 0.000195m)) * 100m) / 100m;
    }

    private static Bar Parse(string line)
    {
        if (line.Split(',') is not [string time, string open, string high, string low, string close, string volume])
        {
            throw new FormatException("Expected six CSV fields.");
        }

        CultureInfo culture = CultureInfo.InvariantCulture;
        DateTimeOffset start = DateTimeOffset.ParseExact(time, "yyyy-MM-dd HH:mm:ss", culture, DateTimeStyles.AssumeUniversal);
        return new Bar("SPY", start, start.AddMinutes(5),
            decimal.Parse(open, culture), decimal.Parse(high, culture), decimal.Parse(low, culture),
            decimal.Parse(close, culture), long.Parse(volume, culture));
    }
}
