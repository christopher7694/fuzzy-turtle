using Xunit;

namespace FuzzyTurtle.Tests;

public sealed class StrategyTests
{
    [Theory]
    [InlineData(9, 0, "Buy")]
    [InlineData(10, 0, "Buy")]
    [InlineData(11, 1, "Sell")]
    [InlineData(10, 1, "Hold")]
    [InlineData(11, 0, "Hold")]
    public void DecidesFromPriceAndPosition(int price, int shares, string expected)
    {
        Assert.Equal(expected, Strategy.Decide(price, shares).ToString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RejectsInvalidPrices(int price)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Strategy.Decide(price, 0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void RejectsUnsupportedPositions(int shares)
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Strategy.Decide(10, shares));
        Assert.Contains("zero or one share", error.Message, StringComparison.Ordinal);
    }
}
