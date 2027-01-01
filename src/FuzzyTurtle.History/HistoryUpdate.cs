namespace FuzzyTurtle.InteractiveBrokers;

internal static class HistoryUpdate
{
    internal static async Task<int> RunAsync(string path, ImportRange requested,
        Func<ImportRange, Task<(HistoricalSchedule, IReadOnlyList<HistoricalBar>)>> download, TextWriter diagnostics)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        bool exists = File.Exists(path);
        List<Bar> saved = exists ? Read(path, requested) : [];
        ImportRange range = saved.Count == 0 ? requested
            : new ImportRange(new DateTimeOffset(saved[^1].Start.UtcDateTime.Date), requested.End);
        (HistoricalSchedule schedule, IReadOnlyList<HistoricalBar> bars) = await download(range);
        bool complete = range.Report(schedule, bars, diagnostics);
        History incoming = ConvertBars(range, bars);
        Dictionary<DateTimeOffset, Bar> overlap = incoming.Bars.ToDictionary(bar => bar.Start);
        int prefixCount = saved.TakeWhile(bar => bar.Start < range.Start).Count();
        foreach (Bar previous in saved.Skip(prefixCount))
        {
            if (overlap.TryGetValue(previous.Start, out Bar? current) && current != previous)
            {
                throw new InvalidDataException(FormattableString.Invariant($"Conflicting saved bar at {previous.Start:u}."));
            }
        }

        if (!complete)
        {
            return 2;
        }

        if (saved.Skip(prefixCount).Any(bar => !overlap.ContainsKey(bar.Start)))
        {
            throw new InvalidDataException("The download omitted a saved bar.");
        }

        if (incoming.Bars.Count == 0)
        {
            throw new InvalidOperationException("No completed bars received.");
        }

        if (saved.Count - prefixCount != incoming.Bars.Count)
        {
            Save(path, incoming, saved.Take(prefixCount), exists);
        }

        return 0;
    }

    internal static History ConvertBars(ImportRange range, IReadOnlyList<HistoricalBar> bars)
    {
        History history = new(range.End);
        foreach (HistoricalBar bar in bars)
        {
            history.Add(bar.Start, bar.Open, bar.High, bar.Low, bar.Close, bar.Volume);
        }

        return history;
    }

    private static List<Bar> Read(string path, ImportRange requested)
    {
        List<Bar> saved = [];
        DateTimeOffset earliest = requested.Start;
        foreach (string line in File.ReadLines(path))
        {
            Bar bar = SpyCsv.Parse(line);
            if (bar.Start < earliest || bar.End > requested.End || bar.Start.Ticks % TimeSpan.FromMinutes(5).Ticks != 0
                || bar.Low <= 0)
            {
                throw new FormatException("Expected ordered five-minute SPY bars with positive prices inside the requested range.");
            }

            saved.Add(bar);
            earliest = bar.End;
        }

        return saved;
    }

    private static void Save(string path, History history, IEnumerable<Bar> prefix, bool exists)
    {
        string temporary = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, Path.GetRandomFileName());
        FileStream stream = File.Open(temporary, FileMode.CreateNew, FileAccess.Write);
        try
        {
            using (stream)
            using (StreamWriter writer = new(stream))
            {
                history.Write(writer, prefix);
            }

            File.Move(temporary, path, exists);
        }
        catch
        {
            File.Delete(temporary);
            throw;
        }
    }
}
