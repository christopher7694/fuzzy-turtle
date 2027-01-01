namespace FuzzyTurtle.InteractiveBrokers;

/// <summary>Five-minute timestamp coverage relative to the supplied regular trading sessions.</summary>
public sealed record HistoricalCoverage(
    int ExpectedCount,
    IReadOnlyList<DateTimeOffset> Missing,
    IReadOnlyList<DateTimeOffset> Unexpected,
    IReadOnlyList<DateTimeOffset> Conflicting,
    IReadOnlyList<TradingSession> IncompleteSessions)
{
    /// <summary>Compare all supplied observations with whole scheduled bars inside [start, end).</summary>
    public static HistoricalCoverage Analyze(HistoricalSchedule schedule, IEnumerable<HistoricalBar> bars,
        DateTimeOffset start, DateTimeOffset end)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(bars);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(end, start);

        Dictionary<DateTimeOffset, HistoricalBar> observed = [];
        SortedSet<DateTimeOffset> conflicting = [];
        foreach (HistoricalBar bar in bars)
        {
            DateTimeOffset time = bar.Start.ToUniversalTime();
            if (!observed.TryAdd(time, bar) && observed[time] != bar)
            {
                conflicting.Add(time);
            }
        }

        HashSet<DateTimeOffset> expected = [];
        SortedSet<DateTimeOffset> missing = [];
        List<TradingSession> incomplete = [];
        foreach (TradingSession session in schedule.Sessions)
        {
            bool complete = true;
            foreach (DateTimeOffset time in Starts(session, start, end))
            {
                expected.Add(time);
                if (!observed.ContainsKey(time))
                {
                    missing.Add(time);
                    complete = false;
                }
                else if (conflicting.Contains(time))
                {
                    complete = false;
                }
            }

            if (!complete)
            {
                incomplete.Add(session);
            }
        }

        DateTimeOffset[] unexpected = [.. observed.Keys.Except(expected).Order()];
        return new HistoricalCoverage(expected.Count, missing.ToList().AsReadOnly(), Array.AsReadOnly(unexpected),
            conflicting.ToList().AsReadOnly(), incomplete.AsReadOnly());
    }

    private static IEnumerable<DateTimeOffset> Starts(TradingSession session, DateTimeOffset start, DateTimeOffset end)
    {
        TimeSpan interval = TimeSpan.FromMinutes(5);
        DateTimeOffset open = session.Start.ToUniversalTime();
        int count = (int)((session.End - open) / interval);
        foreach (int index in Enumerable.Range(0, count))
        {
            DateTimeOffset time = open + interval * index;
            if (time >= start && end - time >= interval)
            {
                yield return time;
            }
        }
    }
}
