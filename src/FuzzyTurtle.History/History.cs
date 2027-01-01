using System.Globalization;

namespace FuzzyTurtle.InteractiveBrokers;

internal sealed class History(DateTimeOffset cutoff)
{
    private DateTimeOffset earliest;
    private readonly List<Bar> bars = [];

    internal IReadOnlyList<Bar> Bars => bars;

    internal void Add(DateTimeOffset start, double? open, double? high, double? low, double? close, decimal? volume)
    {
        if (open is null || high is null || low is null || close is null || volume is null)
        {
            throw new FormatException("Expected all four prices and volume for each SPY bar.");
        }

        start = start.ToUniversalTime();
        if (start.Ticks % TimeSpan.FromMinutes(5).Ticks != 0 || start < earliest || volume != decimal.Truncate(volume.Value))
        {
            throw new FormatException("Expected ordered five-minute bars and whole-share volume.");
        }

        Bar bar = new("SPY", start, start.AddMinutes(5), Price(open.Value), Price(high.Value), Price(low.Value), Price(close.Value), (long)volume.Value);
        earliest = bar.End;
        if (bar.End <= cutoff)
        {
            bars.Add(bar);
        }
    }

    private static decimal Price(double value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        return decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    internal void Write(TextWriter output, IEnumerable<Bar>? prefix = null)
    {
        if (Bars.Count == 0)
        {
            throw new InvalidOperationException("No completed bars received.");
        }

        foreach (Bar bar in (prefix ?? []).Concat(bars))
        {
            output.WriteLine(FormattableString.Invariant($"{bar.Start:yyyy-MM-dd HH:mm:ss},{bar.Open},{bar.High},{bar.Low},{bar.Close},{bar.Volume}"));
        }
    }
}
