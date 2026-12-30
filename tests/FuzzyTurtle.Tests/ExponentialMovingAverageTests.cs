using Xunit;

namespace FuzzyTurtle.Tests;

/// <summary>Checks EMA initialization and subsequent price updates.</summary>
public sealed class ExponentialMovingAverageTests
{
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
