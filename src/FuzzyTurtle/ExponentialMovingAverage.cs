namespace FuzzyTurtle;

internal sealed class ExponentialMovingAverage
{
    private readonly int _period;
    private int _remaining;
    private decimal _sum;
    private decimal _average;

    internal ExponentialMovingAverage(int period)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(period);
        _period = period;
        _remaining = period;
    }

    /// <summary>Returns null until a full period seeds the EMA with its arithmetic mean.</summary>
    internal decimal? Update(decimal price)
    {
        if (_remaining == 0)
        {
            _average += (price - _average) * 2m / (_period + 1m);
            return _average;
        }

        _sum += price;
        _remaining--;
        if (_remaining != 0)
        {
            return null;
        }

        _average = _sum / _period;
        return _average;
    }
}
