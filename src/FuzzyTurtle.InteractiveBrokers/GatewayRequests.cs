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

/// <summary>A five-minute trade observation as returned by the Gateway, possibly still forming.</summary>
public sealed record HistoricalBar(DateTimeOffset Start, double? Open, double? High, double? Low, double? Close,
    decimal? Volume, decimal? WeightedAveragePrice, int? TradeCount);

internal sealed class GatewayRequests
{
    private readonly Lock gate = new();
    private readonly Dictionary<int, Request> pending = [];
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

        List<Contract> matches = await CollectAsync<Contract>(
            id => socket.reqContractDetails(id, query),
            id =>
            {
                if (socket.ServerVersion >= MinServerVer.MIN_SERVER_VER_CANCEL_CONTRACT_DATA)
                {
                    socket.cancelContractData(id);
                }
            }, timeout, token).ConfigureAwait(ConfigureAwaitOptions.None);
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

    internal async Task<IReadOnlyList<HistoricalBar>> HistoryAsync(EClient socket, IbkrContract contract,
        DateTimeOffset end, int days, TimeSpan timeout, CancellationToken token)
    {
        List<IBApi.Bar> bars = await RequestHistoryAsync<IBApi.Bar>(socket, contract, end, days, "5 mins", "TRADES",
            timeout, token).ConfigureAwait(ConfigureAwaitOptions.None);
        return bars.ConvertAll(ToHistoricalBar).AsReadOnly();
    }

    internal async Task<HistoricalSchedule> ScheduleAsync(EClient socket, IbkrContract contract,
        DateTimeOffset end, int days, TimeSpan timeout, CancellationToken token)
    {
        List<ScheduleResponse> responses = await RequestHistoryAsync<ScheduleResponse>(socket, contract, end, days,
            "1 day", "SCHEDULE", timeout, token).ConfigureAwait(ConfigureAwaitOptions.None);
        return responses.Single().ToSchedule();
    }

    private Task<List<T>> RequestHistoryAsync<T>(EClient socket, IbkrContract contract, DateTimeOffset end,
        int days, string barSize, string whatToShow, TimeSpan timeout, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(contract.ContractId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(days);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);

        Contract query = new()
        {
            ConId = contract.ContractId,
            Symbol = contract.Symbol,
            Currency = contract.Currency,
            Exchange = contract.Exchange,
            PrimaryExch = contract.PrimaryExchange,
            SecType = contract.SecurityType,
            TradingClass = contract.TradingClass
        };
        string cutoff = FormattableString.Invariant($"{end.UtcDateTime:yyyyMMdd-HH:mm:ss}");
        string duration = FormattableString.Invariant($"{days} D");
        return CollectAsync<T>(
            id => socket.reqHistoricalData(id, query, cutoff, duration, barSize, whatToShow, 1, 2, false, []),
            socket.cancelHistoricalData, timeout, token);
    }

    private static HistoricalBar ToHistoricalBar(IBApi.Bar bar)
    {
        long seconds = long.Parse(bar.Time, System.Globalization.CultureInfo.InvariantCulture);
        return new HistoricalBar(DateTimeOffset.FromUnixTimeSeconds(seconds),
            Price(bar.Open), Price(bar.High), Price(bar.Low), Price(bar.Close),
            bar.Volume == decimal.MaxValue ? null : bar.Volume,
            bar.WAP == decimal.MaxValue ? null : bar.WAP,
            bar.Count == -1 ? null : bar.Count);
    }

    // The SDK decodes omitted stock prices as zero.
    private static double? Price(double value)
    {
        return value == 0 ? null : value;
    }

    private async Task<List<T>> CollectAsync<T>(Action<int> send, Action<int> cancel, TimeSpan timeout, CancellationToken token)
    {
        Request<T> request = new();
        int id;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(closed, this);
            lastId = NextId(lastId);
            id = lastId;
            pending.Add(id, request);
        }

        try
        {
            send(id);
            await request.Done.Task.WaitAsync(timeout, token).ConfigureAwait(ConfigureAwaitOptions.None);
            return request.Items;
        }
        finally
        {
            if (Take(id) is not null)
            {
                cancel(id);
            }
        }
    }

    internal void Add<T>(int id, T item)
    {
        lock (gate)
        {
            (pending.GetValueOrDefault(id) as Request<T>)?.Items.Add(item);
        }
    }

    internal void Complete(int id)
    {
        if (Take(id) is Request request)
        {
            request.Done.SetResult();
        }
    }

    internal void Fail(int id, int code)
    {
        Take(id)?.Done.SetException(new IbkrRequestException(id, code));
    }

    private Request? Take(int id)
    {
        lock (gate)
        {
            pending.Remove(id, out Request? lookup);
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
                Take(id)!.Done.SetException(new IOException("Gateway disconnected during request."));
            }
        }
    }

    private abstract class Request
    {
        internal TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class Request<T> : Request
    {
        internal List<T> Items { get; } = [];
    }
}
