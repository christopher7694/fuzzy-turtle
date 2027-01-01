using System.Globalization;

namespace FuzzyTurtle.InteractiveBrokers;

internal sealed class History(DateTimeOffset cutoff)
{
    private DateTimeOffset earliest;
    private readonly List<string> rows = [];

    internal void Add(long seconds, double open, double high, double low, double close, decimal volume)
    {
        DateTimeOffset start = DateTimeOffset.FromUnixTimeSeconds(seconds);
        if (seconds % 300 != 0 || start < earliest || volume != decimal.Truncate(volume))
        {
            throw new FormatException("Expected ordered five-minute bars and whole-share volume.");
        }

        Bar bar = new("SPY", start, start.AddMinutes(5), Price(open), Price(high), Price(low), Price(close), (long)volume);
        earliest = bar.End;
        if (bar.End <= cutoff)
        {
            rows.Add(FormattableString.Invariant($"{start:yyyy-MM-dd HH:mm:ss},{bar.Open},{bar.High},{bar.Low},{bar.Close},{bar.Volume}"));
        }
    }

    private static decimal Price(double value)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        return decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    internal void Write(TextWriter output)
    {
        if (rows.Count == 0)
        {
            throw new InvalidOperationException("No completed bars received.");
        }

        foreach (string row in rows)
        {
            output.WriteLine(row);
        }
    }
}
