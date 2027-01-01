using Xunit;

namespace FuzzyTurtle.InteractiveBrokers.Tests;

/// <summary>Compare synthetic five-minute observations against explicit session boundaries.</summary>
public sealed class HistoricalCoverageTests
{
    private static readonly DateTimeOffset Open = new(2026, 3, 6, 9, 30, 0, TimeSpan.FromHours(-5));

    private static HistoricalBar BarAt(DateTimeOffset time)
    {
        return new HistoricalBar(time, 10, 11, 9, 10, 100, 10, 5);
    }

    private static HistoricalSchedule Schedule(params TradingSession[] sessions)
    {
        return new HistoricalSchedule(Open, Open.AddDays(5), "US/Eastern", sessions);
    }

    /// <summary>Only whole bars count, aligned to the session even when the requested range starts mid-bar.</summary>
    [Fact]
    public void ClipsBothBoundaries()
    {
        TradingSession session = new(new DateOnly(2026, 3, 6), Open, Open.AddMinutes(22));
        HistoricalSchedule schedule = Schedule(session);
        HistoricalCoverage coverage = HistoricalCoverage.Analyze(schedule,
            [BarAt(Open.AddMinutes(10)), BarAt(Open.AddMinutes(5))], Open.AddMinutes(1), Open.AddMinutes(19));
        Assert.Equal(2, coverage.ExpectedCount);
        Assert.Empty(coverage.Missing);
        Assert.Empty(coverage.Unexpected);
        Assert.Empty(coverage.Conflicting);
        Assert.Empty(coverage.IncompleteSessions);

        HistoricalCoverage full = HistoricalCoverage.Analyze(schedule, [], Open, Open.AddHours(1));
        Assert.Equal(4, full.ExpectedCount);
        Assert.Equal([Open, Open.AddMinutes(5), Open.AddMinutes(10), Open.AddMinutes(15)], full.Missing);
        Assert.Equal([session], full.IncompleteSessions);
    }

    /// <summary>Weekends, shortened sessions and offset changes do not create expected bars.</summary>
    [Fact]
    public void IdentifiesOnlyScheduledGaps()
    {
        TradingSession friday = new(new DateOnly(2026, 3, 6), Open, Open.AddHours(3.5));
        DateTimeOffset mondayOpen = new(2026, 3, 9, 9, 30, 0, TimeSpan.FromHours(-4));
        TradingSession monday = new(new DateOnly(2026, 3, 9), mondayOpen, mondayOpen.AddHours(6.5));
        TradingSession tuesday = new(new DateOnly(2026, 3, 10), mondayOpen.AddDays(1), mondayOpen.AddDays(1).AddHours(6.5));
        HistoricalSchedule schedule = Schedule(friday, monday, tuesday);
        HistoricalCoverage coverage = HistoricalCoverage.Analyze(schedule,
            [BarAt(mondayOpen), BarAt(friday.End.AddMinutes(-5)), BarAt(mondayOpen.AddMinutes(5))],
            friday.End.AddMinutes(-5), mondayOpen.AddMinutes(15));
        Assert.Equal(4, coverage.ExpectedCount);
        Assert.Equal([mondayOpen.AddMinutes(10)], coverage.Missing);
        Assert.Equal(TimeSpan.Zero, coverage.Missing[0].Offset);
        Assert.Equal([monday], coverage.IncompleteSessions);
        Assert.Empty(coverage.Unexpected);
    }

    /// <summary>A missing field is distinct from a missing interval. Extra timestamps cannot fill gaps.</summary>
    [Fact]
    public void ReportsUnexpectedTimesInOrder()
    {
        TradingSession session = new(new DateOnly(2026, 3, 6), Open, Open.AddMinutes(10));
        HistoricalBar partial = BarAt(Open) with
        {
            Close = null
        };
        HistoricalCoverage coverage = HistoricalCoverage.Analyze(Schedule(session),
            [BarAt(session.End), partial, BarAt(Open.AddMinutes(1)), BarAt(Open.AddMinutes(-5))],
            Open, session.End);
        Assert.Equal(2, coverage.ExpectedCount);
        Assert.Equal([Open.AddMinutes(5)], coverage.Missing);
        Assert.Equal([Open.AddMinutes(-5), Open.AddMinutes(1), session.End], coverage.Unexpected);
        Assert.All(coverage.Unexpected, time => Assert.Equal(TimeSpan.Zero, time.Offset));
        Assert.Equal([session], coverage.IncompleteSessions);
    }

    /// <summary>Equal duplicates represent one observation. Different values at one instant conflict.</summary>
    [Fact]
    public void DistinguishesConflictsFromDuplicates()
    {
        TradingSession first = new(new DateOnly(2026, 3, 6), Open, Open.AddMinutes(5));
        TradingSession second = new(first.TradingDate, first.End, first.End.AddMinutes(10));
        HistoricalBar a = BarAt(Open);
        HistoricalBar b = BarAt(first.End);
        HistoricalBar c = BarAt(first.End.AddMinutes(5));
        HistoricalCoverage coverage = HistoricalCoverage.Analyze(Schedule(first, second),
            [a, a with { Start = Open.ToUniversalTime() }, c, c with { Volume = 0 }, b, b with { Close = null }, b],
            Open, second.End);
        Assert.Equal(3, coverage.ExpectedCount);
        Assert.Empty(coverage.Missing);
        Assert.Empty(coverage.Unexpected);
        Assert.Equal([b.Start, c.Start], coverage.Conflicting);
        Assert.Equal([second], coverage.IncompleteSessions);
    }

    /// <summary>No sessions provide no evidence of expected timestamps.</summary>
    [Fact]
    public void PreservesEmptySchedule()
    {
        HistoricalCoverage coverage = HistoricalCoverage.Analyze(Schedule(), [BarAt(Open)], Open, Open.AddDays(1));
        Assert.Equal(0, coverage.ExpectedCount);
        Assert.Equal([Open], coverage.Unexpected);
        Assert.Empty(coverage.IncompleteSessions);
        Assert.Empty(coverage.Missing);
    }

    /// <summary>Require explicit input and a positive interval.</summary>
    [Fact]
    public void ValidatesArguments()
    {
        DateTimeOffset end = Open.AddHours(1);
        Assert.Throws<ArgumentNullException>(() => HistoricalCoverage.Analyze(null!, [], Open, end));
        Assert.Throws<ArgumentNullException>(() => HistoricalCoverage.Analyze(Schedule(), null!, Open, end));
        Assert.Throws<ArgumentOutOfRangeException>(() => HistoricalCoverage.Analyze(Schedule(), [], Open, Open));
        Assert.Throws<ArgumentOutOfRangeException>(() => HistoricalCoverage.Analyze(Schedule(), [], end, Open));
    }
}
