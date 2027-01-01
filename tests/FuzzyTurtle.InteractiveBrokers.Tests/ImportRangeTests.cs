using System.Globalization;
using Xunit;

namespace FuzzyTurtle.InteractiveBrokers.Tests;

/// <summary>Checks the importer's UTC boundaries and diagnostics without connecting to a Gateway.</summary>
public sealed class ImportRangeTests
{
    private static readonly DateTimeOffset End = new(2026, 6, 15, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The default is five days ending twenty minutes ago.</summary>
    [Fact]
    public void DefaultsToDelayedRange()
    {
        ImportRange range = ImportRange.Parse([], End.AddMinutes(20));
        Assert.Equal(new ImportRange(End.AddDays(-5), End), range);
    }

    /// <summary>Explicit dates can span multiple pages up to the exact cutoff.</summary>
    [Fact]
    public void ParsesUtcDates()
    {
        ImportRange range = ImportRange.Parse(["2026-06-01", "2026-06-15"], End.AddMinutes(20));
        Assert.Equal(End.AddDays(-14), range.Start);
        Assert.Equal(End, range.End);
        Assert.Equal(14, range.Days);
    }

    /// <summary>Reject malformed, empty, inverted and too recent ranges.</summary>
    [Theory]
    [InlineData("2026-06-01")]
    [InlineData("2026-06-01", "2026-06-02", "extra")]
    [InlineData("2026-02-30", "2026-06-02")]
    [InlineData("2026-06-01", "06/02/2026")]
    [InlineData("2026-06-01", "2026-06-01")]
    [InlineData("2026-06-02", "2026-06-01")]
    [InlineData("2026-06-01", "2026-06-15")]
    public void RejectsInvalidRange(params string[] args)
    {
        Assert.Throws<FormatException>(() => ImportRange.Parse(args, End.AddMinutes(19)));
    }

    /// <summary>Equal counts can hide a missing bar and an unrelated observation.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void ChecksTimestamps(bool missing, bool unexpected)
    {
        ImportRange range = new(End.AddDays(-14), End);
        DateTimeOffset open = range.Start.AddHours(14);
        HistoricalSchedule schedule = new(range.Start, End, "UTC", [new(new DateOnly(2026, 6, 1), open, open.AddMinutes(5))]);
        HistoricalBar bar = new(open, 10, 11, 9, 10, 100, null, null);
        List<HistoricalBar> bars = [];
        if (!missing)
        {
            bars.Add(bar);
        }

        if (unexpected)
        {
            bars.Add(bar with
            {
                Start = open.AddMinutes(5)
            });
        }

        using StringWriter diagnostics = new(CultureInfo.InvariantCulture);
        Assert.Equal(!missing && !unexpected, range.Report(schedule, bars, diagnostics));
        string report = diagnostics.ToString();
        Assert.Contains("1 expected", report, StringComparison.Ordinal);
        Assert.Equal(missing, report.Contains("Missing bar at 2026-06-01 14:00:00Z", StringComparison.Ordinal));
        Assert.Equal(unexpected, report.Contains("Unexpected bar at 2026-06-01 14:05:00Z", StringComparison.Ordinal));
    }
}
