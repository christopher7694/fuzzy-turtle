using IBApi;
using Xunit;

namespace FuzzyTurtle.Paper.Tests;

/// <summary>Checks broker callback handling without a real account or socket.</summary>
public sealed class GatewayTests
{
    private static readonly DateTimeOffset Open = new(2027, 1, 4, 15, 0, 0, TimeSpan.Zero);

    private static PaperGateway Connect(Ledger? previous)
    {
        PaperGateway gateway = new(previous);
        gateway.managedAccounts("DU1X,");
        gateway.nextValidId(22);
        gateway.contractDetails(201, new ContractDetails
        {
            Contract = PaperGateway.Spy(42),
            LiquidHours = "20270104:0930-20270104:1600",
            TimeZoneId = "US/Eastern"
        });
        gateway.accountSummary(202, "DU1X", "NetLiquidation", "40000", "USD");
        gateway.currentTime(Open.ToUnixTimeSeconds());
        return gateway;
    }

    /// <summary>Changing accounts, introducing a second account or losing connectivity stops the snapshot.</summary>
    [Theory]
    [InlineData("U123")]
    [InlineData("")]
    [InlineData("DU1X,DU2")]
    [InlineData("DU2")]
    [InlineData("DU")]
    public void AccountGuard(string reported)
    {
        PaperGateway gateway = new(new Ledger("DU1X", 42));
        gateway.managedAccounts(reported);
        Assert.Throws<IOException>(gateway.Capture);
    }

    /// <summary>Proves a lost response cannot cause a second submission after restart.</summary>
    [Fact]
    public void LostAcknowledgement()
    {
        string path = Path.GetTempFileName();
        CancellationToken stop = TestContext.Current.CancellationToken;
        try
        {
            using (Journal journal = new(path))
            {
                PaperGateway gateway = Connect(null);
                Snapshot view = gateway.Capture();
                Assert.False(gateway.Apply(journal, false, view, FailSubmission, FailCancellation, stop));
                Assert.Null(journal.State!.Pending);
                Assert.Throws<IOException>(() => gateway.Apply(journal, true, view, (id, contract, order) =>
                {
                    Assert.Equal(22, id);
                    Assert.Equal(42, contract.ConId);
                    Assert.Equal(order.OrderRef, journal.State.Pending!.Reference);
                    throw new IOException("Disconnected after sending.");
                }, FailCancellation, stop));
            }

            using Journal resumed = new(path);
            PaperGateway recovered = Connect(resumed.State);
            Assert.False(recovered.Apply(resumed, true, recovered.Capture(), FailSubmission, FailCancellation, stop));
            recovered.position("DU1X", PaperGateway.Spy(42), 1, 555);
            Execution fill = new()
            {
                OrderId = 22,
                ClientId = 1729,
                OrderRef = "unrelated",
                AcctNumber = "DU1X",
                Side = "BOT",
                CumQty = 1,
                AvgPrice = 555,
                ExecId = "one"
            };
            recovered.execDetails(203, PaperGateway.Spy(42), fill);
            Assert.Null(recovered.Capture().Fill);
            fill.OrderRef = resumed.State!.Pending!.Reference;
            recovered.execDetails(203, PaperGateway.Spy(42), fill);
            Assert.False(recovered.Apply(resumed, true, recovered.Capture(), FailSubmission, FailCancellation, stop));
            Assert.Equal(555, resumed.State!.Cost);
            Assert.Null(resumed.State.Pending);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>An open order must match before cancellation. Cancellation alone cannot establish a fill.</summary>
    [Fact]
    public void CancelOnlyOwnedOrder()
    {
        Ledger pending = Cycle.Reserve(new Ledger("DU1X", 42), Open.AddMinutes(-2), 21);
        PaperGateway gateway = Connect(pending);
        Order order = PaperGateway.BuildOrder(pending);
        order.OrderId = 21;
        order.ClientId = 1729;
        gateway.openOrder(21, PaperGateway.Spy(42), order, new OrderState());
        string path = Path.GetTempFileName();
        try
        {
            using Journal journal = new(path);
            int cancelled = 0;
            Assert.True(gateway.Apply(journal, true, gateway.Capture(),
                FailSubmission, id => cancelled = id, TestContext.Current.CancellationToken));
            Assert.Equal(21, cancelled);
            Assert.True(journal.State!.Pending!.CancelRequested);
            PaperGateway next = Connect(journal.State);
            order.FilledQuantity = 0;
            order.ClientId = 0;
            order.OrderId = 0;
            next.completedOrder(PaperGateway.Spy(42), order, new OrderState { Status = "Cancelled" });
            Assert.Null(Cycle.Evaluate(journal.State, next.Capture()).State.Pending);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Failures during collection invalidate the entire snapshot.</summary>
    [Fact]
    public void InterruptedSnapshot()
    {
        PaperGateway gateway = Connect(null);
        gateway.error(-1, 0, 1100, "disconnected", "");
        Assert.Throws<IOException>(gateway.Capture);
        Assert.Equal(40000, Connect(null).Capture().Equity);
    }

    /// <summary>The continuous loop retries after downtime and the viewer can read during the run.</summary>
    [Fact]
    public void RecoversAndReports()
    {
        string path = Path.GetTempFileName();
        try
        {
            using CancellationTokenSource stop = new();
            using Journal journal = new(path);
            int attempts = 0;
            int result = Program.Run(journal, false, () =>
            {
                if (++attempts < 3)
                {
                    throw new IOException("Synthetic disconnect.");
                }

                PaperGateway gateway = Connect(null);
                gateway.Apply(journal, false, gateway.Capture(), FailSubmission, FailCancellation, stop.Token);
                Assert.Equal(0, Journal.View(path, false, false));
                Assert.Equal(0, Journal.View(path, false, true));
                stop.Cancel();
            }, TimeSpan.Zero, stop.Token);
            Assert.Equal(0, result);
            Assert.Equal(3, attempts);
            Assert.Equal(40000, journal.State!.Equity);
            using StreamReader reader = new(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            string[] entries = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(4, entries.Length);
            Assert.Contains("Synthetic disconnect.", entries[0], StringComparison.Ordinal);
            Assert.Contains("Stopped.", entries[3], StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A torn reservation must never silently roll back to an earlier position.</summary>
    [Fact]
    public void IncompleteJournal()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{}");
            Assert.Throws<InvalidDataException>(() => new Journal(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
    private static void FailSubmission(int id, Contract contract, Order order)
    {
        Assert.Fail("Unexpected submission.");
    }

    private static void FailCancellation(int id)
    {
        Assert.Fail("Unexpected cancellation.");
    }
}
