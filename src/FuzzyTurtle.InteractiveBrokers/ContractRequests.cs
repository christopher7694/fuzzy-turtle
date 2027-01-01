using IBApi;

namespace FuzzyTurtle.InteractiveBrokers;

/// <summary>A stock or ETF identified by symbol, currency and primary listing exchange.</summary>
public sealed record Stock(string Symbol, string Currency, string PrimaryExchange);

/// <summary>The unique contract returned by IBKR for a stock lookup.</summary>
public sealed record IbkrContract(int ContractId, string Symbol, string Currency, string Exchange,
    string PrimaryExchange, string SecurityType, string TradingClass);

/// <summary>An IBKR error associated with a specific request.</summary>
public sealed class IbkrRequestException(int requestId, int errorCode)
    : IOException($"Gateway error {errorCode} for request {requestId}.")
{
    /// <summary>The session-local request identifier.</summary>
    public int RequestId { get; } = requestId;

    /// <summary>The numeric error reported by the Gateway.</summary>
    public int ErrorCode { get; } = errorCode;
}

internal sealed class ContractRequests
{
    private readonly Lock gate = new();
    private readonly Dictionary<int, Lookup> pending = [];
    private int lastId;
    private bool closed;

    internal static int NextId(int previous)
    {
        return checked(previous + 1);
    }

    internal async Task<IbkrContract> ResolveAsync(EClient socket, Stock stock, TimeSpan timeout, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(stock);
        ArgumentException.ThrowIfNullOrWhiteSpace(stock.Symbol);
        ArgumentException.ThrowIfNullOrWhiteSpace(stock.Currency);
        ArgumentException.ThrowIfNullOrWhiteSpace(stock.PrimaryExchange);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);

        Contract query = new()
        {
            Symbol = stock.Symbol,
            SecType = "STK",
            Currency = stock.Currency,
            PrimaryExch = stock.PrimaryExchange,
            Exchange = "SMART"
        };

        Lookup lookup = new();
        int id;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(closed, this);
            lastId = NextId(lastId);
            id = lastId;
            pending.Add(id, lookup);
        }

        try
        {
            socket.reqContractDetails(id, query);
            List<Contract> matches = await lookup.Done.Task.WaitAsync(timeout, token).ConfigureAwait(ConfigureAwaitOptions.None);
            if (matches.Count != 1)
            {
                throw new InvalidOperationException($"Expected one contract, received {matches.Count}.");
            }

            Contract match = matches[0];
            return match.ConId <= 0
                ? throw new InvalidDataException("Missing IBKR contract ID.")
                : new IbkrContract(match.ConId, match.Symbol, match.Currency, match.Exchange,
                    match.PrimaryExch, match.SecType, match.TradingClass);
        }
        finally
        {
            if (Take(id) is not null && socket.ServerVersion >= MinServerVer.MIN_SERVER_VER_CANCEL_CONTRACT_DATA)
            {
                socket.cancelContractData(id);
            }
        }
    }

    internal void Add(int id, Contract contract)
    {
        lock (gate)
        {
            pending.GetValueOrDefault(id)?.Matches.Add(contract);
        }
    }

    internal void Complete(int id)
    {
        if (Take(id) is Lookup lookup)
        {
            lookup.Done.SetResult(lookup.Matches);
        }
    }

    internal void Fail(int id, int code)
    {
        Take(id)?.Done.SetException(new IbkrRequestException(id, code));
    }

    private Lookup? Take(int id)
    {
        lock (gate)
        {
            pending.Remove(id, out Lookup? lookup);
            return lookup;
        }
    }

    internal void Close()
    {
        lock (gate)
        {
            closed = true;
            foreach (int id in pending.Keys)
            {
                Take(id)!.Done.SetException(new IOException("Gateway disconnected during contract resolution."));
            }
        }
    }

    private sealed class Lookup
    {
        internal List<Contract> Matches { get; } = [];
        internal TaskCompletionSource<List<Contract>> Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
