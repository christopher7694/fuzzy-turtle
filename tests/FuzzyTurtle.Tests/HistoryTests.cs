using System.Globalization;
using FuzzyTurtle.InteractiveBrokers;
using Xunit;

namespace FuzzyTurtle.Tests;

/// <summary>Checks the importer without a Gateway connection.</summary>
public sealed class HistoryTests
{
    /// <summary>Preserves gaps and prices and omits a forming bar.</summary>
    [Fact]
    public void WritesOnlyCompletedBars()
    {
        History history = new(DateTimeOffset.UnixEpoch.AddMinutes(15));
        history.Add(0, 10.12, 11, 9, 10, 1250);
        history.Add(600, 10, 12, 8, 11, 100);
        history.Add(900, 11, 12, 8, 10, 90);
        using StringWriter output = new(CultureInfo.InvariantCulture);
        history.Write(output);
        Assert.Equal($"1970-01-01 00:00:00,10.12,11,9,10,1250{output.NewLine}1970-01-01 00:10:00,10,12,8,11,100{output.NewLine}", output.ToString());
    }

    /// <summary>Rejects invalid timestamps and fractional share counts.</summary>
    [Fact]
    public void RejectsInvalidHistory()
    {
        History history = new(DateTimeOffset.UnixEpoch);
        Assert.Throws<InvalidOperationException>(() => history.Write(TextWriter.Null));
        Assert.Throws<FormatException>(() => history.Add(1, 1, 1, 1, 1, 1));
        Assert.Throws<FormatException>(() => history.Add(0, 1, 1, 1, 1, 1.5m));
        Assert.Throws<ArgumentException>(() => history.Add(0, 2, 1, 1, 1, 1));
        history.Add(300, 1, 1, 1, 1, 1);
        Assert.Throws<FormatException>(() => history.Add(300, 1, 1, 1, 1, 1));
    }
}
