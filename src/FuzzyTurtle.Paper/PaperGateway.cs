using System.Globalization;
using System.Net;
using System.Net.Sockets;
using IBApi;

namespace FuzzyTurtle.Paper;

internal sealed class PaperGateway(Ledger? previous) : DefaultEWrapper
{
    private const int Client = 1729;
    private const int Port = 4002;
    private readonly List<ContractDetails> contracts = [];
    private readonly Dictionary<int, decimal> positions = [];
    private readonly Dictionary<string, Execution> fills = [with(StringComparer.Ordinal)];
    private readonly List<Order> orders = [];
    private string? account;
    private int next;
    private decimal? equity;
    private bool positionsDone;
    private bool summaryDone;
    private bool contractsDone;
    private bool ordersDone;
    private bool executionsDone;
    private bool completedDone;
    private bool cancelled;
    private DateTimeOffset? now;
    private int? awaiting;
    private string? response;
    private string? failure;

    private sealed class Socket(PaperGateway handler, EReaderSignal signal, TcpClient transport)
        : EClientSocket(handler, signal)
    {
        protected override Stream createClientStream(string host, int port)
        {
            return transport.GetStream();
        }
    }

    internal void Poll(Journal journal, bool execute, CancellationToken stop)
    {
        using TcpClient transport = new();
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(40));
        using CancellationTokenRegistration registration = timeout.Token.Register(transport.Dispose);
        transport.Connect(IPAddress.Loopback, Port);
        EReaderMonitorSignal signal = new();
        Socket socket = new(this, signal, transport);
        socket.eConnect("127.0.0.1", Port, Client);
        EReader reader = new(socket, signal);
        ReadUntil(reader, () => account != null && next > 0);
        socket.reqContractDetails(201, Spy());
        socket.reqPositions();
        socket.reqAccountSummary(202, "All", "NetLiquidation");
        socket.reqAllOpenOrders();
        socket.reqExecutions(203, new ExecutionFilter());
        ReadUntil(reader, () => positionsDone && summaryDone && contractsDone && ordersDone && executionsDone);
        if (previous?.Pending != null)
        {
            socket.reqCompletedOrders(true);
            ReadUntil(reader, () => completedDone);
        }

        socket.reqCurrentTime();
        ReadUntil(reader, () => now.HasValue);
        Snapshot view = Capture();
        if (!Apply(journal, execute, view,
            (id, contract, order) => socket.placeOrder(id, contract, order),
            id => socket.cancelOrder(id, new OrderCancel()), stop))
        {
            return;
        }

        ReadUntil(reader, () => response != null);
        journal.Record(response!, journal.State!);
    }

    internal bool Apply(Journal journal, bool execute, Snapshot view,
        Action<int, Contract, Order> submit, Action<int> cancel, CancellationToken stop)
    {
        Decision decision = Cycle.Evaluate(previous ?? new Ledger(view.Account, view.Contract), view);
        if (previous?.Equity is > 0 && Math.Abs(view.Equity - previous.Equity.Value) >= previous.Equity.Value / 2)
        {
            journal.Record("Large equity change. Check for an external adjustment.", previous, view);
        }

        string mode = execute ? "Paper" : "Observe";
        journal.Record($"[{mode}] {decision.Reason}", decision.State, view);
        if (!execute || decision.Action == ActionKind.Wait)
        {
            return false;
        }

        stop.ThrowIfCancellationRequested();
        if (decision.Action == ActionKind.Submit)
        {
            Ledger reserved = Cycle.Reserve(decision.State, view.Now, next);
            journal.Record("Reserved before submission.", reserved);
            awaiting = next;
            submit(next, Spy(view.Contract), BuildOrder(reserved));
        }
        else
        {
            awaiting = decision.State.Pending!.Id;
            journal.Record("Cancellation requested.", decision.State with
            {
                Pending = decision.State.Pending with
                {
                    CancelRequested = true
                }
            });
            cancel(awaiting.Value);
        }

        return true;
    }

    private void ReadUntil(EReader reader, Func<bool> complete)
    {
        while (!complete())
        {
            if (!reader.putMessageToQueue())
            {
                throw new IOException("Gateway disconnected.");
            }

            reader.processMsgs();
            ThrowIfFailed();
        }
    }

    private void ThrowIfFailed()
    {
        if (failure != null)
        {
            throw new IOException(failure);
        }
    }

    internal static Contract Spy(int id = 0)
    {
        return new()
        {
            ConId = id,
            Symbol = "SPY",
            SecType = "STK",
            Exchange = "SMART",
            PrimaryExch = "ARCA",
            Currency = "USD"
        };
    }

    internal static Order BuildOrder(Ledger state)
    {
        return new()
        {
            Account = state.Account,
            OrderRef = state.Pending!.Reference,
            Action = state.Cost.HasValue ? "SELL" : "BUY",
            OrderType = "MKT",
            TotalQuantity = 1,
            Tif = "DAY",
            OutsideRth = false,
            Transmit = true
        };
    }

    internal Snapshot Capture()
    {
        ThrowIfFailed();
        ContractDetails detail = Resolve();
        Contract spy = detail.Contract;
        return BuildSnapshot(detail, spy);
    }

    private ContractDetails Resolve()
    {
        ContractDetails detail = contracts.Single();
        Contract spy = detail.Contract;
        return spy.ConId <= 0 || spy.Symbol != "SPY" || spy.SecType != "STK" || spy.Currency != "USD"
            || spy.PrimaryExch != "ARCA" || detail.TimeZoneId is not ("US/Eastern" or "America/New_York" or "EST")
            ? throw new InvalidDataException("Unexpected SPY details.")
            : detail;
    }

    private Snapshot BuildSnapshot(ContractDetails detail, Contract spy)
    {
        Execution? fill = fills.Values.Where(item => item.OrderRef == previous?.Pending?.Reference
            && item.ClientId == Client && item.OrderId == previous?.Pending?.Id
            && item.Side == (previous?.Cost.HasValue == true ? "SLD" : "BOT")).MaxBy(item => item.CumQty);
        return new(account!, spy.ConId, now!.Value, detail.LiquidHours, positions.GetValueOrDefault(spy.ConId),
            equity ?? throw new InvalidDataException("No USD equity."),
            positions.Any(pair => pair.Key != spy.ConId && pair.Value != 0),
            orders.Count > 0, orders.Count == 1 && Matches(orders[0]), (decimal?)fill?.AvgPrice, fill?.CumQty ?? 0, cancelled);
    }

    private bool Matches(Order order)
    {
        return previous?.Pending is { } pending && order.ClientId == Client
            && order.OrderId == pending.Id && order.OrderRef == pending.Reference && order.TotalQuantity == 1
            && order.Action == (previous.Cost.HasValue ? "SELL" : "BUY");
    }

    public override void managedAccounts(string accountsList)
    {
        string id = accountsList.TrimEnd(',');
        if (!id.StartsWith("DU", StringComparison.Ordinal) || id.Length <= 2 || !id[2..].All(char.IsAsciiLetterOrDigit)
            || (previous != null && id != previous.Account) || (account != null && id != account))
        {
            failure = "Expected one matching paper account.";
            return;
        }

        account = id;
    }

    public override void nextValidId(int orderId)
    {
        next = orderId;
    }

    public override void currentTime(long time)
    {
        now = DateTimeOffset.FromUnixTimeSeconds(time);
    }

    public override void contractDetails(int reqId, ContractDetails contractDetails)
    {
        contracts.Add(contractDetails);
    }

    public override void contractDetailsEnd(int reqId)
    {
        contractsDone = true;
    }

    public override void positionEnd()
    {
        positionsDone = true;
    }

    public override void accountSummaryEnd(int reqId)
    {
        summaryDone = true;
    }

    public override void openOrderEnd()
    {
        ordersDone = true;
    }

    public override void execDetailsEnd(int reqId)
    {
        executionsDone = true;
    }

    public override void completedOrdersEnd()
    {
        completedDone = true;
    }

    public override void completedOrder(Contract contract, Order order, OrderState orderState)
    {
        if (order.Account == account && contract.ConId == previous?.Contract && previous.Pending != null
            && order.OrderRef == previous.Pending.Reference && order.Action == (previous.Cost.HasValue ? "SELL" : "BUY")
            && orderState.Status == "Cancelled" && order.FilledQuantity == 0)
        {
            cancelled = true;
        }
    }

    public override void position(string account, Contract contract, decimal pos, double avgCost)
    {
        if (account != this.account)
        {
            failure = "Unexpected position account.";
        }

        positions[contract.ConId] = pos;
    }

    public override void accountSummary(int reqId, string account, string tag, string value, string currency)
    {
        if (account == this.account && tag == "NetLiquidation" && currency == "USD")
        {
            equity = decimal.Parse(value, CultureInfo.InvariantCulture);
        }
    }

    public override void openOrder(int orderId, Contract contract, Order order, OrderState orderState)
    {
        if (order.Account != account || contract.ConId != previous?.Contract)
        {
            failure = "Unexpected open order.";
        }

        orders.Add(order);
    }

    public override void execDetails(int reqId, Contract contract, Execution execution)
    {
        if (execution.AcctNumber == account && contract.ConId == previous?.Contract)
        {
            fills[execution.ExecId] = execution;
        }
    }

    public override void orderStatus(int orderId, string status, decimal filled, decimal remaining, double avgFillPrice,
        long permId, int parentId, double lastFillPrice, int clientId, string whyHeld, double mktCapPrice)
    {
        if (orderId == awaiting && clientId == Client)
        {
            response = FormattableString.Invariant($"{status}. Filled {filled}, remaining {remaining}, average {avgFillPrice}.");
        }
    }

    public override void error(int id, long errorTime, int errorCode, string errorMsg, string advancedOrderRejectJson)
    {
        if (errorCode is not (2104 or 2106 or 2107 or 2108 or 2158))
        {
            failure = FormattableString.Invariant($"Gateway error {errorCode}.");
        }
    }

    public override void error(Exception e)
    {
        failure = "Gateway protocol error.";
    }

    public override void error(string str)
    {
        failure = "Gateway message error.";
    }
}
