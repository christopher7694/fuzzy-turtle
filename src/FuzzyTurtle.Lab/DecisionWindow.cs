namespace FuzzyTurtle.Lab;

internal sealed record Arrival(int Time, Request Request);

internal sealed record WindowResult(List<Decision> Decisions, List<Arrival> Late);

internal static class DecisionWindow
{
    // Times are synthetic ticks. A proposal at the cutoff is still on time.
    internal static WindowResult Decide(CashBook book, int cutoff, IEnumerable<Arrival> arrivals)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cutoff);
        Arrival[] batch = [.. arrivals];
        foreach (Arrival arrival in batch)
        {
            ArgumentNullException.ThrowIfNull(arrival);
            ArgumentNullException.ThrowIfNull(arrival.Request);
            ArgumentOutOfRangeException.ThrowIfNegative(arrival.Time);
            ArgumentException.ThrowIfNullOrWhiteSpace(arrival.Request.Owner);
        }

        if (batch.Select(a => a.Request.Owner).Distinct(StringComparer.Ordinal).Count() != batch.Length)
        {
            throw new ArgumentException("Duplicate strategy in window", nameof(arrivals));
        }

        List<Arrival> late = [.. batch.Where(a => a.Time > cutoff)
            .OrderBy(a => a.Time).ThenBy(a => a.Request.Owner, StringComparer.Ordinal)];
        // The book applies priority and its ordinal owner tie-break to the whole batch.
        List<Decision> decisions = book.Allocate(batch.Where(a => a.Time <= cutoff).Select(a => a.Request));
        return new WindowResult(decisions, late);
    }
}
