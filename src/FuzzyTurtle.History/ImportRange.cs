using System.Globalization;

namespace FuzzyTurtle.InteractiveBrokers;

internal sealed record ImportRange(DateTimeOffset Start, DateTimeOffset End)
{
    internal int Days => (End - Start).Days;

    internal static ImportRange Parse(string[] args, DateTimeOffset now)
    {
        DateTimeOffset cutoff = now.ToUniversalTime().AddMinutes(-20);
        if (args.Length == 0)
        {
            return new ImportRange(cutoff.AddDays(-5), cutoff);
        }

        if (args.Length != 2 || !TryDate(args[0], out DateTimeOffset start) || !TryDate(args[1], out DateTimeOffset end) || end <= start)
        {
            throw new FormatException("Supply two UTC dates as yyyy-MM-dd (inclusive start, exclusive end) or omit both.");
        }

        ImportRange range = new(start, end);
        return end > cutoff
            ? throw new FormatException("The exclusive end must be at least 20 minutes in the past.")
            : range;
    }

    private static bool TryDate(string value, out DateTimeOffset date)
    {
        return DateTimeOffset.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out date);
    }

    internal bool Report(HistoricalSchedule schedule, IReadOnlyList<HistoricalBar> bars, TextWriter diagnostics)
    {
        HistoricalCoverage coverage = HistoricalCoverage.Analyze(schedule, bars, Start, End);
        diagnostics.WriteLine(FormattableString.Invariant(
            $"SPY {Start:u} to {End:u} (exclusive): {coverage.ExpectedCount} expected, {bars.Count} received, {coverage.IncompleteSessions.Count} incomplete sessions."));
        foreach (DateTimeOffset time in coverage.Missing)
        {
            diagnostics.WriteLine(FormattableString.Invariant($"Missing bar at {time:u}."));
        }

        foreach (DateTimeOffset time in coverage.Unexpected)
        {
            diagnostics.WriteLine(FormattableString.Invariant($"Unexpected bar at {time:u}."));
        }

        return coverage.Missing.Count == 0 && coverage.Unexpected.Count == 0;
    }
}
