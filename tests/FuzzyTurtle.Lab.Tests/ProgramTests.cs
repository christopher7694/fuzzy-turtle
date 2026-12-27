using System.Text.Json;
using Xunit;

namespace FuzzyTurtle.Lab.Tests;

public sealed class ProgramTests
{
    private static readonly string SamplePath = Path.Combine(AppContext.BaseDirectory, "day.json");

    [Fact]
    public void SampleReconcilesAllThreeCasesAndRendersTheirInputs()
    {
        string input = File.ReadAllText(SamplePath);
        string html = Program.Render(input).ReplaceLineEndings("");
        Assert.Equal(html, Program.Render(input).ReplaceLineEndings(""));
        Assert.StartsWith("<!doctype html>", html, StringComparison.Ordinal);
        Assert.EndsWith("</main></body></html>", html, StringComparison.Ordinal);
        Assert.Contains("Where did the cash go?", html, StringComparison.Ordinal);
        Assert.Contains("Quote history and simulation rules", html, StringComparison.Ordinal);
        Assert.Contains("<tr><td>2</td><td>9.97</td><td>9.98</td><td>20</td><td>9.94</td><td>9.95</td><td>10</td></tr>", html, StringComparison.Ordinal);
        Assert.Contains("Run 1</a></td><td>1000</td><td>0</td><td>449.40</td><td>561.00</td><td>1</td><td>1010.40</td><td>10.40</td>", html, StringComparison.Ordinal);
        Assert.Contains("Run 2</a></td><td>1000</td><td>100</td><td>449.40</td>", html, StringComparison.Ordinal);
        Assert.Contains("Run 3</a></td><td>1000</td><td>100</td><td>491.40</td><td>510.00</td><td>4</td><td>1001.40</td><td>1.40</td>", html, StringComparison.Ordinal);
        Assert.Contains("<section id=\"run2\"><small>Run 3</small><h2>Net gain 1.40 USD</h2>", html, StringComparison.Ordinal);
        Assert.Contains("Rank 30 &middot; Slice 20 &middot; Timer 35 &middot; Hold 5 min", html, StringComparison.Ordinal);
        Assert.Contains("<tr><td>Timer</td><td>Y</td><td>35</td><td>10.00</td><td>351.00</td><td>98.00</td><td><strong>Insufficient cash</strong></td></tr>", html, StringComparison.Ordinal);
        Assert.Contains("<b>Approved</b>", html, StringComparison.Ordinal);
        Assert.Contains("negative shares indicate a sale", html, StringComparison.Ordinal);
        Assert.Contains("<tr><td>7</td><td>Timer</td><td>Y</td><td>-30</td><td>9.75</td><td>1</td></tr>", html, StringComparison.Ordinal);
        Assert.Contains("costs and proceeds include fees", html, StringComparison.Ordinal);
        Assert.Contains("<tr><td>Timer</td><td>Y</td><td>0</td><td>5</td><td>298.50</td><td>291.50</td><td>9.75</td><td>-7.00</td></tr>", html, StringComparison.Ordinal);
        Assert.Contains("Back to comparison", html, StringComparison.Ordinal);
        Assert.Contains("Follow orders and cash", html, StringComparison.Ordinal);
        Assert.Contains("<tr><td>2</td><td>Slice</td><td>No size left</td><td>0</td><td>799.40</td><td>701.00</td><td>98.40</td></tr>", html, StringComparison.Ordinal);
        Assert.Contains("Sell 30, cancel 5", html, StringComparison.Ordinal);
        Assert.Equal(html.Split("<details").Length, html.Split("</details>").Length);
        Assert.Equal(html.Split("<table>").Length, html.Split("</table>").Length);
        Assert.Equal(html.Split("<article>").Length, html.Split("</article>").Length);
        Assert.Contains("</details></section>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void LongerHoldLetsTimerFinishBuyingBeforeTheLastMark()
    {
        string input = File.ReadAllText(SamplePath).Replace("\"HoldMinutes\": 5", "\"HoldMinutes\": 6", StringComparison.Ordinal);
        string html = Program.Render(input).ReplaceLineEndings("");
        Assert.Contains("<tr><td>7</td><td>Timer</td><td>Buy 5</td><td>5</td>", html, StringComparison.Ordinal);
        Assert.Contains("<td>1002.35</td><td>2.35</td>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Sell 30", html, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsIncompleteUnknownAndDuplicateFields()
    {
        string input = File.ReadAllText(SamplePath);
        Assert.Throws<JsonException>(() => Program.Render(input.Replace("\"Cash\": 1000,", "", StringComparison.Ordinal)));
        Assert.Throws<JsonException>(() => Program.Render(input.Replace("\"Cash\"", "\"Other\": 0, \"Cash\"", StringComparison.Ordinal)));
        Assert.Throws<JsonException>(() => Program.Render(input.Replace("\"Cash\"", "\"Cash\": 0, \"Cash\"", StringComparison.Ordinal)));
        Assert.Throws<JsonException>(() => Program.Render("""{"History":null,"Cases":[]}"""));
        Assert.Throws<ArgumentNullException>("experiment", () => Program.Render("null"));
        Assert.Throws<ArgumentNullException>("settings", () => Program.Render("""{"History":[],"Cases":[null]}"""));
        Assert.Throws<ArgumentNullException>("row", () => Program.Render("""{"History":[null],"Cases":[null]}"""));
        Assert.Throws<ArgumentOutOfRangeException>(() => Program.Render("""{"History":[],"Cases":[]}"""));
    }

    [Fact]
    public void CommandExplainsUsageAndInputErrors()
    {
        using StringWriter usage = new(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(2, Program.Run([], usage));
        Assert.Equal("Supply an experiment JSON path and a new HTML path.", usage.ToString().Trim());
        using StringWriter errors = new(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(1, Program.Run([Path.Combine(AppContext.BaseDirectory, "missing.json"), "unused"], errors));
        Assert.Contains("missing.json", errors.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void CommandCreatesANewFileOnlyAfterValidatingEveryCase()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        string output = Path.Combine(folder, "report.html");
        string bad = Path.Combine(folder, "bad.json");
        try
        {
            Assert.Equal(2, Program.Run([SamplePath, output, bad], TextWriter.Null));
            Assert.Equal(1, Program.Run([bad, output], TextWriter.Null));
            string input = File.ReadAllText(SamplePath);
            File.WriteAllText(bad, input.Replace("\"Rank\": 30", "\"Rank\": -1", StringComparison.Ordinal));
            Assert.Equal(1, Program.Run([bad, output], TextWriter.Null));
            Assert.False(File.Exists(output));
            File.WriteAllText(bad, "{");
            Assert.Equal(1, Program.Run([bad, output], TextWriter.Null));
            File.WriteAllText(bad, input.Replace("9.80", decimal.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("10.00", decimal.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
            Assert.Equal(1, Program.Run([bad, output], TextWriter.Null));
            Assert.Equal(0, Program.Main([SamplePath, output]));
            Assert.Equal(Program.Render(input), File.ReadAllText(output));
            File.WriteAllText(output, "keep");
            Assert.Equal(1, Program.Run([SamplePath, output], TextWriter.Null));
            Assert.Equal("keep", File.ReadAllText(output));
        }
        finally
        {
            File.Delete(bad);
            File.Delete(output);
            Directory.Delete(folder);
        }
    }
}
