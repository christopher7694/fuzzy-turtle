using Xunit;

namespace FuzzyTurtle.Tests;

/// <summary>Checks the console startup contract.</summary>
public sealed class ProgramTests
{
    /// <summary>Propagates live mode rejection to the calling process.</summary>
    [Fact]
    public void LiveModeReturnsFailureExitCode()
    {
        Assert.Equal(2, Program.Main(["--live"]));
    }

    /// <summary>Only an implicit or explicit dry run can start.</summary>
    [Theory]
    [InlineData]
    [InlineData("--dry-run")]
    public void ReportsDryRun(params string[] args)
    {
        using StringWriter output = new();
        using StringWriter error = new();

        Assert.Equal(0, Program.Run(args, output, error, TextReader.Null));
        Assert.Equal("Dry run. No orders will be sent." + Environment.NewLine, output.ToString());
        Assert.Empty(error.ToString());
    }

    /// <summary>Rejects live mode and invalid arguments.</summary>
    [Theory]
    [InlineData("--compare-spy", "bad")]
    [InlineData("--live")]
    [InlineData("--unknown")]
    [InlineData("--replay-spy", "2026-02-29")]
    [InlineData("--replay-spy", "2026-1-1")]
    [InlineData("--replay-spy", "2026-01-01", "extra")]
    [InlineData("--unknown", "2026-01-01")]
    [InlineData("--dry-run", "--live")]
    public void RejectsUnsupportedArguments(params string[] args)
    {
        using StringWriter output = new();
        using StringWriter error = new();

        Assert.Equal(2, Program.Run(args, output, error, TextReader.Null));
        Assert.Empty(output.ToString());
        Assert.Equal("Only dry runs are supported. Usage: FuzzyTurtle [--dry-run | --replay-spy [yyyy-MM-dd] | --compare-spy [yyyy-MM-dd]]" + Environment.NewLine,
            error.ToString());
    }
}
