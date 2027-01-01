namespace FuzzyTurtle.InteractiveBrokers;

/// <summary>Retrieves ranges of five-minute regular-session bars using one paper connection.</summary>
public static class HistoricalRanges
{
    /// <summary>Return ordered bars wholly inside [start, end). Report each successful page's end time.</summary>
    public static Task<IReadOnlyList<HistoricalBar>> GetHistoricalRangeAsync(this IbkrClient client,
        IbkrContract contract, DateTimeOffset start, DateTimeOffset end, TimeSpan pageTimeout,
        IProgress<DateTimeOffset>? progress = null, CancellationToken cancellationToken = default)
    {
        return GetHistoricalRangeAsync(client, contract, start, end, pageTimeout, Task.Delay, progress, cancellationToken);
    }

    internal static async Task<IReadOnlyList<HistoricalBar>> GetHistoricalRangeAsync(this IbkrClient client,
        IbkrContract contract, DateTimeOffset start, DateTimeOffset end, TimeSpan pageTimeout,
        Func<TimeSpan, CancellationToken, Task> delay, IProgress<DateTimeOffset>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(end, start);
        SortedDictionary<DateTimeOffset, HistoricalBar> bars = [];
        DateTimeOffset cursor = start.ToUniversalTime();
        while (true)
        {
            // Leave a day of overlap. Advance by time even when a page contains no trades.
            DateTimeOffset pageEnd = cursor.AddTicks(Math.Min((end - cursor).Ticks, TimeSpan.FromDays(4).Ticks));
            IReadOnlyList<HistoricalBar> page = await client.GetHistoricalBarsAsync(
                contract, pageEnd, 5, pageTimeout, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.None);
            Merge(bars, page, start, pageEnd);
            progress?.Report(pageEnd);
            if (pageEnd == end)
            {
                return bars.Values.ToList().AsReadOnly();
            }

            cursor = pageEnd;
            await delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(ConfigureAwaitOptions.None);
        }
    }

    private static void Merge(SortedDictionary<DateTimeOffset, HistoricalBar> bars,
        IReadOnlyList<HistoricalBar> page, DateTimeOffset start, DateTimeOffset pageEnd)
    {
        foreach (HistoricalBar bar in page)
        {
            if (bar.Start < start || pageEnd - bar.Start < TimeSpan.FromMinutes(5))
            {
                continue;
            }

            if (bars.TryGetValue(bar.Start, out HistoricalBar? previous) && previous != bar)
            {
                throw new InvalidDataException(FormattableString.Invariant($"Conflicting historical bars at {bar.Start:u}."));
            }

            bars[bar.Start] = bar;
        }
    }
}
