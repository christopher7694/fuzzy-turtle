namespace FuzzyTurtle;

internal enum TradeAction
{
    Hold,
    Buy,
    Sell
}

internal static class Strategy
{
    internal static TradeAction Decide(decimal price, decimal shares)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(price);
        return (price <= 10, shares) switch
        {
            (true, 0) => TradeAction.Buy,
            (false, 1) => TradeAction.Sell,
            (true, 1) or (false, 0) => TradeAction.Hold,
            _ => throw new InvalidOperationException("The example strategy supports only zero or one share.")
        };
    }
}
