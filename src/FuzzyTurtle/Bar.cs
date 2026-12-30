namespace FuzzyTurtle;

/// <summary>Reported trades for one symbol from Start inclusive to End exclusive.</summary>
internal sealed record Bar
{
    internal Bar(
        string symbol, DateTimeOffset start, DateTimeOffset end,
        decimal? open, decimal? high, decimal? low, decimal? close, long? volume)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(end, start);

        if (high < low)
        {
            throw new ArgumentException("High must be at least low.", nameof(high));
        }

        if (open < low || open > high)
        {
            throw new ArgumentException("Open falls outside the reported range.", nameof(open));
        }

        if (close < low || close > high)
        {
            throw new ArgumentException("Close falls outside the reported range.", nameof(close));
        }

        if (volume < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(volume));
        }

        Symbol = symbol;
        Start = start;
        End = end;
        Open = open;
        High = high;
        Low = low;
        Close = close;
        Volume = volume;
    }

    internal string Symbol
    {
        get;
    }
    internal DateTimeOffset Start
    {
        get;
    }
    internal DateTimeOffset End
    {
        get;
    }
    internal decimal? Open
    {
        get;
    }
    internal decimal? High
    {
        get;
    }
    internal decimal? Low
    {
        get;
    }
    internal decimal? Close
    {
        get;
    }
    internal long? Volume
    {
        get;
    }
}
