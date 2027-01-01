using System.Globalization;
using IBApi;

namespace FuzzyTurtle.InteractiveBrokers;

internal sealed class Program : DefaultEWrapper
{
    // IBKR requires a subscription for requests within the last 15 minutes.
    private readonly DateTimeOffset cutoff = DateTimeOffset.UtcNow.AddMinutes(-20);
    private readonly History history;

    private readonly List<Contract> contracts = [];
    private bool ready;
    private bool paper;
    private bool resolved;
    private bool complete;
    private string? failure;

    private Program()
    {
        history = new History(cutoff);
    }

    private static int Main()
    {
        Program client = new();
        try
        {
            client.Download();
            client.history.Write(Console.Out);
            return 0;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or FormatException or OverflowException)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private void Download()
    {
        EReaderMonitorSignal signal = new();
        EClientSocket socket = new(this, signal);
        try
        {
            socket.eConnect("127.0.0.1", 4002, 37);
            EReader reader = new(socket, signal);
            reader.Start();
            WaitUntil(() => ready && paper);
            socket.reqContractDetails(1, new Contract { Symbol = "SPY", SecType = "STK", Exchange = "SMART", Currency = "USD", PrimaryExch = "ARCA" });
            WaitUntil(() => resolved);
            Contract spy = contracts.Single();
            string end = cutoff.ToString("yyyyMMdd-HH:mm:ss", CultureInfo.InvariantCulture);
            socket.reqHistoricalData(2, spy, end, "5 D", "5 mins", "TRADES", 1, 2, false, []);
            WaitUntil(() => complete);

            void WaitUntil(Func<bool> done)
            {
                long deadline = Environment.TickCount64 + 45000;
                while (failure is null && !done())
                {
                    if (!socket.IsConnected() || Environment.TickCount64 >= deadline)
                    {
                        throw new InvalidOperationException("Paper Gateway disconnected or timed out.");
                    }

                    Thread.Sleep(50);
                    reader.processMsgs();
                }

                if (failure is not null)
                {
                    throw new InvalidOperationException(failure);
                }
            }
        }
        finally
        {
            socket.eDisconnect();
        }
    }

    public override void nextValidId(int orderId)
    {
        ready = true;
    }

    public override void managedAccounts(string accountsList)
    {
        string[] accounts = accountsList.Split(',', StringSplitOptions.RemoveEmptyEntries);
        paper = accounts.Length > 0 && accounts.All(account => account.StartsWith("DU", StringComparison.Ordinal));
        if (!paper)
        {
            failure = "Expected only DU paper accounts.";
        }
    }

    public override void contractDetails(int reqId, ContractDetails contractDetails)
    {
        contracts.Add(contractDetails.Contract);
    }

    public override void contractDetailsEnd(int reqId)
    {
        resolved = true;
    }

    public override void historicalData(int reqId, IBApi.Bar bar)
    {
        history.Add(long.Parse(bar.Time, CultureInfo.InvariantCulture), bar.Open, bar.High, bar.Low, bar.Close, bar.Volume);
    }

    public override void historicalDataEnd(int reqId, string start, string end)
    {
        complete = true;
    }

    public override void error(Exception e)
    {
        failure ??= $"Gateway error ({e.GetType().Name}).";
    }

    public override void error(string str)
    {
        failure ??= "Gateway connection error.";
    }

    public override void error(int id, long errorTime, int errorCode, string errorMsg, string advancedOrderRejectJson)
    {
        if (errorCode is not (2104 or 2106 or 2158 or 2107 or 2108))
        {
            failure ??= $"IBKR error {errorCode} for request {id}.";
        }
    }
}
