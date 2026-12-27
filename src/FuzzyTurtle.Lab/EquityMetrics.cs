namespace FuzzyTurtle.Lab;

internal sealed record EquityPoint(int Session, decimal Equity);

internal sealed record Drawdown(decimal Amount, decimal Fraction);

internal static class EquityMetrics
{
    internal static Drawdown MaxDrawdown(IReadOnlyList<EquityPoint> path)
    {
        ArgumentOutOfRangeException.ThrowIfZero(path.Count);
        decimal peak = path[0].Equity;
        decimal amount = 0;
        decimal fraction = 0;
        foreach (EquityPoint point in path)
        {
            peak = Math.Max(peak, point.Equity);
            decimal decline = peak - point.Equity;
            amount = Math.Max(amount, decline);
            if (peak > 0)
            {
                fraction = Math.Max(fraction, decline / peak);
            }
        }

        return new Drawdown(amount, fraction);
    }
}
