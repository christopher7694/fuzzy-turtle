namespace FuzzyTurtle.Lab;

internal sealed record Quote(decimal Bid, decimal Ask, int Size)
{
    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(Bid, CashBook.Fee);
        ArgumentOutOfRangeException.ThrowIfLessThan(Ask, Bid);
        ArgumentOutOfRangeException.ThrowIfNegative(Size);
    }
}

internal sealed record Observation(int Minute, Quote X, Quote Y)
{
    internal Quote For(string symbol)
    {
        return symbol == "X" ? X : Y;
    }
}

internal sealed record Settings(decimal Cash, decimal Reserve, int Rank, int Slice, int Timer, int HoldMinutes);

internal sealed record Trade(int Minute, string Owner, string Symbol, int Shares, decimal Price, decimal Fee);

internal sealed record Result(string Owner, string Symbol, int Shares, decimal Cost, decimal Proceeds, decimal Mark, int Expired)
{
    internal decimal Value => Shares * Mark;
    internal decimal Gain => Value + Proceeds - Cost;
}

internal sealed record Report(List<Decision> Decisions, List<Trade> Trades, List<Result> Positions, decimal Cash)
{
    internal decimal Equity => Cash + Positions.Sum(p => p.Value);
}

internal static class Replay
{
    internal static Report Run(Settings settings, IReadOnlyList<Observation> history)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(settings.HoldMinutes);
        ArgumentOutOfRangeException.ThrowIfLessThan(history.Count, 3);
        CashBook book = new(settings.Cash, settings.Reserve);
        Observation previous = history[0];
        Validate(previous, -1);
        Observation signal = history[1];
        Validate(signal, previous.Minute);
        List<Decision> decisions = book.Allocate(Proposals(settings, previous, signal));
        List<Trade> trades = [];
        int? timerStart = null;
        previous = signal;
        foreach (Observation row in history.Skip(2))
        {
            Validate(row, previous.Minute);
            Execute(book, decisions, trades, row, settings.HoldMinutes, ref timerStart);
            previous = row;
        }

        List<Result> positions = [];
        foreach (Decision decision in decisions.Where(d => d.Approved))
        {
            Request request = decision.Request;
            Holding holding = book[request.Owner];
            int expired = request.Shares - holding.Filled;
            positions.Add(new Result(request.Owner, request.Symbol, holding.Shares,
                holding.Cost, holding.Proceeds, previous.For(request.Symbol).Bid, expired));
        }

        return new Report(decisions, trades, positions, book.Cash.Amount);
    }

    private static void Validate(Observation row, int lastMinute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(row.Minute, lastMinute);
        row.X.Validate();
        row.Y.Validate();
    }

    private static IEnumerable<Request> Proposals(Settings settings, Observation start, Observation signal)
    {
        if (settings.Rank != 0)
        {
            string winner = signal.X.Ask / start.X.Ask >= signal.Y.Ask / start.Y.Ask ? "X" : "Y";
            yield return new Request("Rank", winner, settings.Rank, signal.For(winner).Ask, 1);
        }

        if (settings.Slice != 0)
        {
            yield return new Request("Slice", "X", settings.Slice, signal.X.Ask, 2);
        }

        if (settings.Timer != 0)
        {
            yield return new Request("Timer", "Y", settings.Timer, signal.Y.Ask, 3);
        }
    }

    private static void Execute(CashBook book, List<Decision> decisions, List<Trade> trades,
        Observation row, int holdMinutes, ref int? timerStart)
    {
        Dictionary<string, int> remaining = new()
        {
            ["X"] = row.X.Size,
            ["Y"] = row.Y.Size
        };
        foreach (Decision decision in decisions.Where(d => d.Approved))
        {
            Request order = decision.Request;
            Holding holding = book[order.Owner];
            Quote quote = row.For(order.Symbol);
            if (order.Owner == "Timer" && timerStart.HasValue && row.Minute - timerStart.Value >= holdMinutes)
            {
                int owned = holding.Shares;
                book.Close(order.Owner, quote.Bid);
                trades.Add(new Trade(row.Minute, order.Owner, order.Symbol, -owned, quote.Bid, CashBook.Fee));
                timerStart = null;
                continue;
            }

            int size = Math.Min(holding.Pending, remaining[order.Symbol]);
            if (size == 0 || quote.Ask > order.Limit)
            {
                continue;
            }

            decimal fee = holding.Shares == 0 ? CashBook.Fee : 0;
            book.Fill(new Execution(FormattableString.Invariant($"{row.Minute}/{order.Owner}"), order.Owner, size, quote.Ask));
            remaining[order.Symbol] -= size;
            trades.Add(new Trade(row.Minute, order.Owner, order.Symbol, size, quote.Ask, fee));
            if (order.Owner == "Timer")
            {
                timerStart ??= row.Minute;
            }
        }
    }
}
