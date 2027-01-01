namespace FuzzyTurtle;

/// <summary>A positive quantity buys shares. A negative quantity sells shares.</summary>
internal sealed record MarketOrderIntent(string Symbol, int Shares);

internal sealed record EmaDecision(MarketOrderIntent Order, Bar Trigger, decimal Fast, decimal Slow);

internal sealed class EmaCrossoverStrategy
{
    private readonly ExponentialMovingAverage _fast;
    private readonly ExponentialMovingAverage _slow;
    private int _lastSide;

    internal EmaCrossoverStrategy(IEnumerable<Bar> history, int fastPeriod = 9, int slowPeriod = 21)
    {
        _fast = new(fastPeriod);
        _slow = new(slowPeriod);
        foreach (Bar bar in history)
        {
            Observe(bar);
        }
    }

    internal EmaDecision? Update(Bar bar, bool holding)
    {
        int previous = _lastSide;
        Observe(bar);
        return (previous, _lastSide, holding) switch
        {
            (-1, 1, false) => new(new(bar.Symbol, 10), bar, _fast.Current!.Value, _slow.Current!.Value),
            (1, -1, true) => new(new(bar.Symbol, -10), bar, _fast.Current!.Value, _slow.Current!.Value),
            _ => null
        };
    }

    private void Observe(Bar bar)
    {
        if (bar.Symbol != "SPY")
        {
            throw new ArgumentException("Expected SPY.", nameof(bar));
        }

        if (bar.Close is not decimal close)
        {
            return;
        }

        decimal? fast = _fast.Update(close);
        decimal? slow = _slow.Update(close);
        if (slow is decimal ready && fast != ready)
        {
            _lastSide = decimal.Compare(fast!.Value, ready);
        }
    }
}
