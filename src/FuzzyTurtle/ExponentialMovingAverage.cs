namespace FuzzyTurtle;

internal sealed class ExponentialMovingAverage
{
    private readonly int _period;
    private int _remaining;
    private decimal _sum;

    internal ExponentialMovingAverage(int period)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(period);
        _period = period;
        _remaining = period;
    }

    /// <summary>Consumes any number of historical observations once, oldest first.</summary>
    internal ExponentialMovingAverage(int period, IEnumerable<decimal> history)
        : this(period)
    {
        ArgumentNullException.ThrowIfNull(history);
        foreach (decimal observation in history)
        {
            Update(observation);
        }
    }

    /// <summary>Remains null until a full period seeds the EMA with its arithmetic mean.</summary>
    internal decimal? Current
    {
        get; private set;
    }

    /// <summary>Advances the average by one observation, regardless of elapsed time.</summary>
    internal decimal? Update(decimal observation)
    {
        if (Current is decimal previous)
        {
            Current = previous + ((observation - previous) * 2m / (_period + 1m));
        }
        else
        {
            _sum += observation;
            _remaining--;
            if (_remaining == 0)
            {
                Current = _sum / _period;
            }
        }

        return Current;
    }
}
