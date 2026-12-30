using Xunit;

namespace FuzzyTurtle.Tests;

/// <summary>Checks EMA initialization and subsequent price updates.</summary>
public sealed class ExponentialMovingAverageTests
{
    /// <summary>Empty history is valid, but a missing sequence is a caller error.</summary>
    [Fact]
    public void RejectsNullHistory()
    {
        Assert.Throws<ArgumentNullException>("history", () => new ExponentialMovingAverage(3, null!));
    }

    /// <summary>Moving the boundary between history and updates preserves every subsequent value.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void HistoryMatchesSequentialUpdates(int count)
    {
        decimal[] observations = [10m, 11m, 15m, 14.25m, 10m, 12m];
        ExponentialMovingAverage continuous = new(3);
        foreach (decimal observation in observations.Take(count))
        {
            continuous.Update(observation);
        }

        ExponentialMovingAverage initialized = new(3, observations.Take(count));
        Assert.Equal(continuous.Current, initialized.Current);
        foreach (decimal observation in observations.Skip(count))
        {
            decimal? expected = continuous.Update(observation);
            Assert.Equal(expected, initialized.Update(observation));
            Assert.Equal(expected, initialized.Current);
        }

        Assert.Equal(11.78125m, initialized.Current);
    }

    /// <summary>Requires at least one observation per period.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RejectsNonpositivePeriods(int period)
    {
        Assert.Throws<ArgumentOutOfRangeException>(nameof(period), () => new ExponentialMovingAverage(period));
    }

    /// <summary>A one-period average follows each price exactly.</summary>
    [Fact]
    public void OnePeriodTracksTheLatestPrice()
    {
        ExponentialMovingAverage ema = new(1);

        Assert.Equal(12.35m, ema.Update(12.35m));
        Assert.Equal(10.20m, ema.Update(10.20m));
    }

    /// <summary>Seeds with the first three prices and then gives each new price half the weight.</summary>
    [Fact]
    public void UpdatesFromThePreviousAverageAfterWarmup()
    {
        ExponentialMovingAverage ema = new(3);

        Assert.Null(ema.Update(10m));
        Assert.Null(ema.Update(11m));
        Assert.Equal(12m, ema.Update(15m));
        Assert.Equal(13.125m, ema.Update(14.25m));
        Assert.Equal(11.5625m, ema.Update(10m));
    }
}
