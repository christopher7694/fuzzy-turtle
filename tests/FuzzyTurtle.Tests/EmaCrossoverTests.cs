using Xunit;

namespace FuzzyTurtle.Tests;

/// <summary>Checks the strategy independently of order fills.</summary>
public sealed class EmaCrossoverTests
{
    private static Bar Sample(int index, decimal? close)
    {
        DateTimeOffset start = DateTimeOffset.UnixEpoch.AddMinutes(index * 5);
        return new Bar("SPY", start, start.AddMinutes(5), null, null, null, close, null);
    }

    /// <summary>Equal averages preserve the last strict relationship during warm-up.</summary>
    [Fact]
    public void CrossesThroughEqualityOnce()
    {
        // From 100, a close of 155 gives 111 and 105. A close of 61 brings both to 101.
        Bar[] history = [.. Enumerable.Range(0, 21).Select(i => Sample(i, 100)), Sample(21, 155), Sample(22, 61)];
        EmaCrossoverStrategy strategy = new(history);
        Assert.Null(strategy.Update(Sample(23, 101), true));
        Assert.Null(strategy.Update(Sample(24, null), true));
        Bar trigger = Sample(25, 90);
        Assert.Equal(new EmaDecision(new("SPY", -10), trigger, 98.8m, 100m), strategy.Update(trigger, true));
        Assert.Null(strategy.Update(Sample(26, 90), true));
    }

    /// <summary>Initial direction, a touch and an existing holding cannot open another trade.</summary>
    [Fact]
    public void RequiresTransitionAndEligiblePosition()
    {
        EmaCrossoverStrategy strategy = new([]);
        for (int i = 0; i < 21; i++)
        {
            Assert.Null(strategy.Update(Sample(i, 100), false));
        }

        Assert.Null(strategy.Update(Sample(21, 155), false));
        Assert.Null(strategy.Update(Sample(22, 61), true));
        Assert.Null(strategy.Update(Sample(23, 110), false));
        Assert.Null(strategy.Update(Sample(24, 50), false));
        Assert.Null(strategy.Update(Sample(25, 200), true));
    }

    /// <summary>Rejects unrelated symbols.</summary>
    [Fact]
    public void RequiresSpy()
    {
        Bar other = new("XYZ", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddMinutes(5), null, null, null, 1, null);
        ArgumentException error = Assert.Throws<ArgumentException>("bar", () => new EmaCrossoverStrategy([other]));
        Assert.StartsWith("Expected SPY.", error.Message, StringComparison.Ordinal);
    }
}
