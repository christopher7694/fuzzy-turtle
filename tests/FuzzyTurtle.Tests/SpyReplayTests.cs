using System.Globalization;
using Xunit;

namespace FuzzyTurtle.Tests;

/// <summary>Exercises the offline replay through the console command.</summary>
public sealed class SpyReplayTests
{
    private static string Replay(int count, bool narrowRange = false, string? date = null, int gapDays = 0,
        int[]? holdingCloses = null)
    {
        using StringWriter csv = new(CultureInfo.InvariantCulture);
        for (int i = 0; i < count; i++)
        {
            int close = i switch
            {
                < 21 => 100,
                21 => 99,
                22 => 101,
                _ when holdingCloses is not null => holdingCloses[i - 23],
                _ => 98
            };
            int open = i switch
            {
                23 => 102,
                24 => 95,
                _ => close
            };
            string range = narrowRange ? "102,95" : "105,90";
            DateTimeOffset start = DateTimeOffset.UnixEpoch.AddMinutes(5 * i);
            if (date is not null)
            {
                start = start.AddMinutes(-110).AddDays(i < 22 ? -gapDays : 0);
            }

            csv.WriteLine($"{start:yyyy-MM-dd HH:mm:ss},{open},{range},{close},100");
        }

        using StringReader input = new(csv.ToString());
        using StringWriter output = new();
        string[] args = date is null ? ["--replay-spy"] : ["--replay-spy", date];
        Assert.Equal(0, Program.Run(args, output, TextWriter.Null, input));
        return output.ToString().ReplaceLineEndings("\n");
    }

    private static string RunComparison(int lastClose, params string[] args)
    {
        using StringWriter csv = new(CultureInfo.InvariantCulture);
        for (int i = -27; i <= 1; i++)
        {
            int close = i switch
            {
                -1 => 99,
                0 => 101,
                1 => lastClose,
                _ => 100
            };
            DateTimeOffset start = DateTimeOffset.UnixEpoch.AddMinutes(5 * i);
            csv.WriteLine($"{start:yyyy-MM-dd HH:mm:ss},100,105,90,{close},100");
        }

        using StringReader input = new(csv.ToString());
        using StringWriter output = new();
        Assert.Equal(0, Program.Run(args, output, TextWriter.Null, input));
        return output.ToString().ReplaceLineEndings("\n");
    }

    /// <summary>Each trial starts flat even when its predecessor ends long with a sale pending.</summary>
    [Fact]
    public void ComparesIndependentTrials()
    {
        const string header = "Dry run: 27 warm-up bars, 2 replay bars\n";
        string[] trials = RunComparison(98, "--compare-spy", "1970-01-01").Split("\nEMA ");
        Assert.Equal(4, trials.Length);
        Assert.Equal(header.TrimEnd(), trials[0]);
        Assert.Equal(RunComparison(98, "--replay-spy", "1970-01-01"), header + trials[2]["9/21\n".Length..] + "\n");
        string[] pairs = ["5/13", "9/21", "12/26"];
        string[] averages = ["100.111111/100.020408", "100.040000/100.008264", "100.023669/100.005487"];
        for (int i = 0; i < pairs.Length; i++)
        {
            Assert.StartsWith($"{pairs[i]}\n1970-01-01T00:05:00.0000000+00:00 market 10 SPY close 101 EMA {averages[i]}\n" +
                "1970-01-01T00:05:00.0000000+00:00 equity 0.00 drawdown 0.00\n", trials[i + 1], StringComparison.Ordinal);
            Assert.EndsWith("Shares 10, pending -10, estimated fees 0.00, net P&L -20.10", trials[i + 1].TrimEnd(), StringComparison.Ordinal);
        }
    }

    /// <summary>Changing the second close affects only decisions from that close onward.</summary>
    [Fact]
    public void PreservesEarlierDecisions()
    {
        string[] falling = RunComparison(98, "--compare-spy").Split("\nEMA ");
        string[] rising = RunComparison(105, "--compare-spy").Split("\nEMA ");
        Assert.Equal("Dry run: 14 warm-up bars, 15 replay bars", rising[0]);
        Assert.Equal(4, rising.Length);
        const string last = "1970-01-01T00:10:00";
        for (int i = 1; i <= 3; i++)
        {
            Assert.Equal(falling[i].Split(last)[0], rising[i].Split(last)[0]);
            Assert.Contains("market -10", falling[i], StringComparison.Ordinal);
            Assert.DoesNotContain("market -10", rising[i], StringComparison.Ordinal);
        }
    }

    /// <summary>The first replay close crosses above the warm-up baseline even after a gap.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void EvaluatesFirstAvailableBar(int gapDays)
    {
        string report = Replay(23, date: gapDays == 0 ? "1970-01-01" : "1969-12-31", gapDays: gapDays);
        Assert.StartsWith("Dry run: 22 warm-up bars, 1 replay bars\n" +
            "1970-01-01T00:05:00.0000000+00:00 market 10 SPY close 101 EMA 100.040000/100.008264\n",
            report, StringComparison.Ordinal);
    }

    /// <summary>A date before the file replays every bar.</summary>
    [Fact]
    public void AllowsEmptyWarmUp()
    {
        Assert.StartsWith("Dry run: 0 warm-up bars, 23 replay bars\n", Replay(23, date: "1969-12-30"), StringComparison.Ordinal);
    }

    /// <summary>Fills use the next open with adverse slippage and a sale fee.</summary>
    [Fact]
    public void ReplaysRoundTrip()
    {
        const string expected = """
            Dry run: 22 warm-up bars, 3 replay bars
            1970-01-01T00:05:00.0000000+00:00 market 10 SPY close 101 EMA 100.040000/100.008264
            1970-01-01T00:05:00.0000000+00:00 equity 0.00 drawdown 0.00
            1970-01-01T00:05:00.0000000+00:00 fill 10 SPY at 102.01 fee 0.00
            1970-01-01T00:10:00.0000000+00:00 market -10 SPY close 98 EMA 99.632000/99.825695
            1970-01-01T00:10:00.0000000+00:00 equity -40.10 drawdown 40.10
            1970-01-01T00:10:00.0000000+00:00 fill -10 SPY at 94.99 fee 0.03
            1970-01-01T00:15:00.0000000+00:00 equity -70.23 drawdown 70.23
            Maximum drawdown 70.23 from equity peak 0.00
            Shares 0, pending 0, estimated fees 0.03, net P&L -70.23
            """;
        Assert.Equal(expected.ReplaceLineEndings("\n") + "\n", Replay(25, date: "1970-01-01"));
    }

    /// <summary>A recovery and an equal decline from a higher peak preserve the first maximum.</summary>
    [Fact]
    public void TracksOpenPositionAcrossPeaks()
    {
        string report = Replay(28, date: "1970-01-01", holdingCloses: [104, 103, 105, 104, 105]);
        Assert.Contains("equity 9.90 drawdown 10.00", report, StringComparison.Ordinal);
        Assert.Contains("equity 19.90 drawdown 10.00", report, StringComparison.Ordinal);
        Assert.EndsWith("equity 29.90 drawdown 0.00\n" +
            "Maximum drawdown 10.00 from equity peak 19.90\n" +
            "Shares 10, pending 0, estimated fees 0.00, net P&L 29.90\n", report, StringComparison.Ordinal);
    }

    /// <summary>Adverse slippage stays within the observed range of the fill bar.</summary>
    [Fact]
    public void LimitsSlippageAtBothExtremes()
    {
        string report = Replay(44, narrowRange: true);
        Assert.Contains("fill 10 SPY at 102 fee", report, StringComparison.Ordinal);
        Assert.Contains("fill -10 SPY at 95 fee", report, StringComparison.Ordinal);
    }

    /// <summary>The last bar cannot fill its own proposal.</summary>
    [Fact]
    public void ReportsFinalPendingOrder()
    {
        Assert.EndsWith("Shares 0, pending 10, estimated fees 0.00, net P&L 0.00\n", Replay(23), StringComparison.Ordinal);
        Assert.EndsWith("Shares 10, pending -10, estimated fees 0.00, net P&L -40.10\n", Replay(24), StringComparison.Ordinal);
    }

    /// <summary>Invalid input produces a failure exit code.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("bad")]
    [InlineData("1970-01-01 00:00:00,1,2,1,1,100\n1970-01-01 00:00:00,1,2,1,1,100")]
    [InlineData("1970-01-01 00:00:00,1,2,1,1,100", "1970-01-02")]
    public void RejectsInvalidReplay(string data, string? date = null)
    {
        using StringReader input = new(data);
        using StringWriter error = new();
        using StringWriter output = new();
        string[] args = date is null ? ["--replay-spy"] : ["--replay-spy", date];
        Assert.Equal(2, Program.Run(args, output, error, input));
        Assert.Empty(output.ToString());
        Assert.Equal("Invalid SPY replay data." + Environment.NewLine, error.ToString());
    }

    /// <summary>Distinguishes row format errors from chronology errors.</summary>
    [Theory]
    [InlineData("bad", "Expected six CSV fields.")]
    [InlineData("1970-01-01 00:00:00,1,2,1,1,100\n1970-01-01 00:04:00,1,2,1,1,100", "Bars overlap or are out of order.")]
    public void ExplainsInvalidBars(string data, string reason)
    {
        using StringReader input = new(data);
        Assert.Equal(reason, Assert.Throws<FormatException>(() => SpyReplay.Run(input, TextWriter.Null)).Message);
    }
}
