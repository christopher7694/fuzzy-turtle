using Xunit;

namespace FuzzyTurtle.Tests;

/// <summary>Checks interval identity and consistency of the available measurements.</summary>
public sealed class BarTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;
    private static readonly DateTimeOffset End = Start.AddMinutes(1);

    /// <summary>Preserves distinct prices and volumes larger than a 32-bit count.</summary>
    [Fact]
    public void PreservesReportedTradeActivity()
    {
        Bar bar = new("ABC", Start, End, 12m, 15m, 10m, 11.75m, 3_000_000_000L);

        Assert.Equal(12m, bar.Open);
        Assert.Equal(15m, bar.High);
        Assert.Equal(10m, bar.Low);
        Assert.Equal(11.75m, bar.Close);
        Assert.Equal(3_000_000_000L, bar.Volume);
    }

    /// <summary>A missing close leaves the other measurements available.</summary>
    [Fact]
    public void PreservesPartialData()
    {
        Bar bar = new("XYZ", Start, End, 101.25m, 105m, 98m, null, 1500);

        Assert.Equal("XYZ", bar.Symbol);
        Assert.Equal(Start, bar.Start);
        Assert.Equal(End, bar.End);
        Assert.Equal(101.25m, bar.Open);
        Assert.Equal(105m, bar.High);
        Assert.Equal(98m, bar.Low);
        Assert.Null(bar.Close);
        Assert.Equal(1500L, bar.Volume);
    }

    /// <summary>Volume is independent of price availability.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(20L)]
    public void PreservesVolumeWithoutInventingPrices(long? volume)
    {
        Bar bar = new("XYZ", Start, End, null, null, null, null, volume);

        Assert.Equal(volume, bar.Volume);
        Assert.Null(bar.Open);
        Assert.Null(bar.High);
        Assert.Null(bar.Low);
        Assert.Null(bar.Close);
    }

    /// <summary>All trades can occur at the same price.</summary>
    [Fact]
    public void AcceptsPricesAtBothBounds()
    {
        Bar bar = new("XYZ", Start, End, 10m, 10m, 10m, 10m, null);

        Assert.Equal(10m, bar.Close);
        Assert.Null(bar.Volume);
    }

    /// <summary>Identify the conflicting field even when other measurements are missing.</summary>
    [Fact]
    public void RejectsContradictoryPrices()
    {
        ArgumentException range = Assert.Throws<ArgumentException>("high",
            () => new Bar("XYZ", Start, End, null, 9m, 10m, null, null));
        Assert.StartsWith("High must be at least low.", range.Message, StringComparison.Ordinal);

        ArgumentException open = Assert.Throws<ArgumentException>("open",
            () => new Bar("XYZ", Start, End, 9m, null, 10m, null, null));
        Assert.StartsWith("Open falls outside the reported range.", open.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>("open", () => new Bar("XYZ", Start, End, 11m, 10m, null, null, null));

        ArgumentException close = Assert.Throws<ArgumentException>("close",
            () => new Bar("XYZ", Start, End, null, null, 10m, 9m, null));
        Assert.StartsWith("Close falls outside the reported range.", close.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>("close", () => new Bar("XYZ", Start, End, null, 10m, null, 11m, null));
    }

    /// <summary>Rejects negative volume even when no prices are available.</summary>
    [Fact]
    public void RejectsNegativeVolume()
    {
        Assert.Throws<ArgumentOutOfRangeException>("volume",
            () => new Bar("XYZ", Start, End, null, null, null, null, -1));
    }

    /// <summary>A bar needs a symbol and an interval of positive duration.</summary>
    [Fact]
    public void RequiresIdentity()
    {
        Assert.Throws<ArgumentNullException>("symbol", () => new Bar(null!, Start, End, null, null, null, null, null));
        Assert.Throws<ArgumentException>("symbol", () => new Bar(" ", Start, End, null, null, null, null, null));
        Assert.Throws<ArgumentOutOfRangeException>("end", () => new Bar("XYZ", Start, Start, null, null, null, null, null));
        Assert.Throws<ArgumentOutOfRangeException>("end", () => new Bar("XYZ", End, Start, null, null, null, null, null));
    }
}
