using Xunit;

namespace FuzzyTurtle.InteractiveBrokers.Tests;

/// <summary>Exercises incremental imports with synthetic downloads and local files.</summary>
public sealed class HistoryUpdateTests : IDisposable
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;
    private static readonly ImportRange Range = new(Start, Start.AddDays(3));
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory();

    private string Csv => Path.Combine(directory.FullName, "spy.csv");

    /// <summary>Remove only the files created for this test.</summary>
    public void Dispose()
    {
        directory.Delete(true);
    }

    /// <summary>Resume on the last saved day, compare numeric fields and avoid duplicate rows on retry.</summary>
    [Fact]
    public async Task ExtendsAndRepeatsAsync()
    {
        ImportRange initial = new(Start, Start.AddDays(2));
        Assert.Equal(0, await HistoryUpdate.RunAsync(Csv, initial, range =>
        {
            Assert.Equal(initial, range);
            return Download(range);
        }, TextWriter.Null));

        string original = File.ReadAllText(Csv);
        File.WriteAllText(Csv, original.Replace(",10,", ",10.00,", StringComparison.Ordinal));
        Assert.Equal(0, await HistoryUpdate.RunAsync(Csv, Range, range =>
        {
            Assert.Equal(new ImportRange(Start.AddDays(1), Range.End), range);
            return Download(range);
        }, TextWriter.Null));

        string[] rows = File.ReadAllLines(Csv);
        Assert.Equal(["1970-01-01 00:00:00,10.00,11,9,10.00,100", "1970-01-02 00:00:00,10,11,9,10,100",
            "1970-01-03 00:00:00,10,11,9,10,100"], rows);
        File.WriteAllText(Csv, string.Join("\n", rows));
        byte[] before = File.ReadAllBytes(Csv);
        Assert.Equal(0, await HistoryUpdate.RunAsync(Csv, Range, range =>
        {
            Assert.Equal(Start.AddDays(2), range.Start);
            return Download(range);
        }, TextWriter.Null));
        Assert.Equal(before, File.ReadAllBytes(Csv));
        Assert.Single(directory.GetFiles());
    }

    /// <summary>Neither interrupted downloads nor inconsistent data can replace saved observations.</summary>
    [Fact]
    public async Task PreservesOriginalAsync()
    {
        const string Original = "1970-01-01 00:00:00,10,11,9,10,100";
        File.WriteAllText(Csv, Original);
        await Assert.ThrowsAsync<IOException>(() => HistoryUpdate.RunAsync(Csv, Range,
            _ => throw new IOException(), TextWriter.Null));
        Assert.Equal(Original, File.ReadAllText(Csv));
        await Assert.ThrowsAsync<InvalidDataException>(() => HistoryUpdate.RunAsync(Csv, Range,
            range => Download(range, 101), TextWriter.Null));
        Assert.Equal(Original, File.ReadAllText(Csv));
        await Assert.ThrowsAsync<InvalidDataException>(() => HistoryUpdate.RunAsync(Csv, Range,
            range => Download(new ImportRange(range.Start.AddDays(1), range.End)), TextWriter.Null));
        Assert.Equal(Original, File.ReadAllText(Csv));
        Assert.Equal(2, await HistoryUpdate.RunAsync(Csv, Range, range => Download(range, omitLast: true), TextWriter.Null));
        Assert.Equal(Original, File.ReadAllText(Csv));
        Assert.Single(directory.GetFiles());
    }

    /// <summary>Reject invalid input before downloading.</summary>
    [Theory]
    [InlineData("invalid")]
    [InlineData("1970-01-01 00:00:00,10,11,9,10,100\n1970-01-01 00:00:00,10,11,9,10,100")]
    [InlineData("1970-01-01 00:00:00,10,11,0,10,100")]
    [InlineData("1970-01-04 00:00:00,10,11,9,10,100")]
    [InlineData("1970-01-01 00:01:00,10,11,9,10,100")]
    public async Task RejectsInvalidFileAsync(string row)
    {
        File.WriteAllText(Csv, row);
        await Assert.ThrowsAsync<FormatException>(() => HistoryUpdate.RunAsync(Csv, Range,
            _ => throw new InvalidOperationException(), TextWriter.Null));
        Assert.Equal(row, File.ReadAllText(Csv));
    }

    private static Task<(HistoricalSchedule, IReadOnlyList<HistoricalBar>)> Download(ImportRange range,
        int volume = 100, bool omitLast = false)
    {
        List<TradingSession> sessions = [];
        List<HistoricalBar> bars = [];
        for (DateTimeOffset day = range.Start; day < range.End; day = day.AddDays(1))
        {
            sessions.Add(new(DateOnly.FromDateTime(day.UtcDateTime), day, day.AddMinutes(5)));
            if (!omitLast || day.AddDays(1) < range.End)
            {
                bars.Add(new(day, 10, 11, 9, 10, volume, null, null));
            }
        }

        return Task.FromResult<(HistoricalSchedule, IReadOnlyList<HistoricalBar>)>(
            (new(range.Start, range.End, "UTC", sessions), bars));
    }
}
