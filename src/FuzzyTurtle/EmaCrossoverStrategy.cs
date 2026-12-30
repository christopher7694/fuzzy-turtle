namespace FuzzyTurtle;

/// <summary>A positive quantity buys shares. A negative quantity sells shares.</summary>
internal sealed record MarketOrderIntent(string Symbol, int Shares);

internal sealed record EmaDecision(MarketOrderIntent Order, Bar Trigger, decimal Fast, decimal Slow);

internal sealed class EmaCrossoverStrategy
{
    private readonly ExponentialMovingAverage _fast = new(9);
    private readonly ExponentialMovingAverage _slow = new(21);
    private int _lastSide;

    internal EmaCrossoverStrategy(IEnumerable<Bar> history)
    {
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
