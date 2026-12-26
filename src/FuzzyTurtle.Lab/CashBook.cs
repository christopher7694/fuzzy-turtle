using FuzzyTurtle.Finance.Primitives;

namespace FuzzyTurtle.Lab;

// Each strategy submits one buy for the decision window. Prices and fees are in USD.
internal sealed record Request(string Owner, string Symbol, int Shares, decimal Limit, int Priority)
{
    internal decimal Required => Shares * Limit + CashBook.Fee;
}

internal sealed record Decision(Request Request, decimal Available, bool Approved);

internal sealed record Execution(string Id, string Owner, int Shares, decimal Price);

internal sealed class Holding(Request request)
{
    internal Request Request => request;

    internal decimal Proceeds
    {
        get; private set;
    }

    internal int Shares => Closed ? 0 : Filled;

    private bool Closed
    {
        get; set;
    }

    internal int Filled
    {
        get; private set;
    }

    internal decimal Cost
    {
        get; private set;
    }

    internal bool CancellationRequested
    {
        get; set;
    }

    internal bool Cancelled
    {
        get; set;
    }

    internal int Pending => Cancelled ? 0 : request.Shares - Filled;
    internal decimal Committed => Pending * request.Limit + (Shares == 0 && !Cancelled ? CashBook.Fee : 0);

    internal void Close(decimal proceeds)
    {
        Closed = true;
        Cancelled = true;
        Proceeds = proceeds;
    }

    internal void Apply(int shares, decimal debit)
    {
        Filled += shares;
        Cost += debit;
    }
}

internal sealed class CashBook
{
    internal const decimal Fee = 1m;

    private readonly Dictionary<string, Holding> holdings = [];
    private readonly Dictionary<string, Execution> executions = [];

    internal CashBook(decimal cash, decimal reserve)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(reserve);
        ArgumentOutOfRangeException.ThrowIfLessThan(cash, reserve);
        Cash = new Money(cash, Currency.USD);
        Reserve = reserve;
    }

    internal Money Cash
    {
        get; private set;
    }

    internal decimal Reserve
    {
        get;
    }

    internal decimal Committed => holdings.Values.Sum(h => h.Committed);
    internal decimal Available => Cash.Amount - Reserve - Committed;
    internal Holding this[string owner] => holdings[owner];

    internal List<Decision> Allocate(IEnumerable<Request> proposals)
    {
        Request[] ordered = [.. proposals.OrderBy(r => r.Priority)
            .ThenBy(r => r.Owner, StringComparer.Ordinal)];
        HashSet<string> owners = new(holdings.Keys, StringComparer.Ordinal);
        foreach (Request request in ordered)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(request.Owner);
            ArgumentException.ThrowIfNullOrWhiteSpace(request.Symbol);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.Shares);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.Limit);
            // Check arithmetic for the entire batch before reserving any cash.
            _ = request.Required;
            if (!owners.Add(request.Owner))
            {
                throw new ArgumentException("Duplicate strategy", nameof(proposals));
            }
        }

        List<Decision> decisions = [];
        foreach (Request request in ordered)
        {
            bool approved = request.Required <= Available;
            decisions.Add(new Decision(request, Available, approved));
            if (approved)
            {
                holdings.Add(request.Owner, new Holding(request));
            }
        }

        return decisions;
    }

    internal void RequestCancellation(string owner)
    {
        holdings[owner].CancellationRequested = true;
    }

    internal void ConfirmCancellation(string owner)
    {
        Holding holding = holdings[owner];
        if (!holding.CancellationRequested)
        {
            throw new InvalidOperationException("Cancellation was not requested");
        }

        holding.Cancelled = true;
    }

    internal void Close(string owner, decimal bid)
    {
        // In this simulation the exit cancels any unfilled entry balance atomically.
        Holding holding = holdings[owner];
        ArgumentOutOfRangeException.ThrowIfLessThan(bid, Fee);
        ArgumentOutOfRangeException.ThrowIfZero(holding.Shares);
        decimal proceeds = holding.Shares * bid - Fee;
        Cash += new Money(proceeds, Currency.USD);
        holding.Close(proceeds);
    }

    internal void Fill(Execution fill)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fill.Id);
        if (executions.TryGetValue(fill.Id, out Execution? previous))
        {
            if (previous != fill)
            {
                throw new InvalidOperationException("Conflicting execution");
            }

            return;
        }

        Holding holding = holdings[fill.Owner];
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fill.Shares);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(fill.Shares, holding.Pending);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fill.Price);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(fill.Price, holding.Request.Limit);

        decimal debit = fill.Price * fill.Shares + (holding.Shares == 0 ? Fee : 0);
        Cash -= new Money(debit, Currency.USD);
        holding.Apply(fill.Shares, debit);
        executions.Add(fill.Id, fill);
    }
}
