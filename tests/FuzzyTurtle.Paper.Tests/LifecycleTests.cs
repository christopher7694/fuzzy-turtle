using IBApi;
using Xunit;

namespace FuzzyTurtle.Paper.Tests;

/// <summary>Exercises the runner with synthetic account records and exchange hours.</summary>
public sealed class LifecycleTests
{
    private const string Hours = "20270101:CLOSED;20270102:CLOSED;20270103:CLOSED;20270104:0930-20270104:1600;20270105:0930-20270105:1300";
    private static readonly Ledger Flat = new("DU123", 42);
    private static readonly Snapshot Monday = new("DU123", 42, new DateTimeOffset(2027, 1, 4, 14, 30, 0, TimeSpan.Zero),
        Hours, 0, 1000000, false, false, false, null, 0);

    /// <summary>Checks a holiday, weekend, regular open, early close and the closing buffer.</summary>
    [Theory]
    [InlineData(-4320, false)]
    [InlineData(-2880, false)]
    [InlineData(-1440, false)]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(384, true)]
    [InlineData(385, false)]
    [InlineData(1644, true)]
    [InlineData(1645, false)]
    public void SessionWindow(int minutes, bool trade)
    {
        Decision result = Cycle.Evaluate(Flat, Monday with
        {
            Now = Monday.Now.AddMinutes(minutes)
        });
        Assert.Equal(trade ? ActionKind.Submit : ActionKind.Wait, result.Action);
    }

    /// <summary>The account reset has no effect on gross strategy drawdown.</summary>
    [Fact]
    public void RoundTrip()
    {
        Ledger buy = Cycle.Reserve(Flat, Monday.Now, 10);
        Order order = PaperGateway.BuildOrder(buy);
        Assert.Equal("BUY", order.Action);
        Assert.Equal("DU123", order.Account);
        Assert.Equal(1, order.TotalQuantity);
        Assert.Equal("MKT", order.OrderType);
        Assert.Equal("DAY", order.Tif);
        Assert.False(order.OutsideRth);
        Assert.True(order.Transmit);
        Assert.Equal(buy.Pending!.Reference, order.OrderRef);
        Snapshot longPosition = Monday with
        {
            Position = 1,
            Fill = 500,
            Filled = 1
        };
        Ledger held = Cycle.Evaluate(buy, longPosition).State;
        Assert.Null(held.Pending);
        Assert.Equal(500, held.Cost);
        Assert.Equal(ActionKind.Wait, Cycle.Evaluate(held, longPosition).Action);
        Snapshot tuesday = longPosition with
        {
            Now = Monday.Now.AddDays(1),
            Equity = 40000
        };
        Decision exit = Cycle.Evaluate(held, tuesday);
        Assert.Equal(ActionKind.Submit, exit.Action);
        Ledger sell = Cycle.Reserve(exit.State, tuesday.Now, 11);
        Assert.Equal("SELL", PaperGateway.BuildOrder(sell).Action);
        Assert.NotEqual(order.OrderRef, sell.Pending!.Reference);
        Snapshot closed = tuesday with
        {
            Position = 0,
            Fill = 498
        };
        Ledger done = Cycle.Evaluate(sell, closed).State;
        Assert.Null(done.Cost);
        Assert.Equal(40000, done.Equity);
        Assert.Equal(-2, done.Gross);
        Assert.Equal(2, done.Drawdown);
        Assert.Equal(ActionKind.Wait, Cycle.Evaluate(done, closed).Action);
    }

    /// <summary>Ambiguous submissions and partial fills cannot trigger another entry.</summary>
    [Fact]
    public void RestartAndCancel()
    {
        string path = Path.GetTempFileName();
        try
        {
            Ledger pending = Cycle.Reserve(Flat, Monday.Now, 7);
            using (Journal journal = new(path))
            {
                journal.Record("Reserved", pending);
                Assert.Throws<IOException>(() => new Journal(path));
            }

            using Journal recovered = new(path);
            Assert.Equal(pending, recovered.State);
            Assert.Equal(ActionKind.Wait, Cycle.Evaluate(recovered.State!, Monday).Action);
            Snapshot partial = Monday with
            {
                Filled = 0.5m,
                Fill = 100,
                Position = 0.5m
            };
            Assert.Equal(pending.Pending, Cycle.Evaluate(pending, partial).State.Pending);
            Snapshot open = partial with
            {
                Open = true,
                Own = true,
                Now = Monday.Now.AddMinutes(2)
            };
            Assert.Equal(ActionKind.Cancel, Cycle.Evaluate(pending, open).Action);
            Assert.Equal(ActionKind.Wait, Cycle.Evaluate(pending, open with
            {
                Own = false
            }).Action);
            Assert.Equal(ActionKind.Wait, Cycle.Evaluate(pending, open with
            {
                Now = Monday.Now
            }).Action);
            Ledger cancelling = pending with
            {
                Pending = pending.Pending! with
                {
                    CancelRequested = true
                }
            };
            Assert.Equal(ActionKind.Wait, Cycle.Evaluate(cancelling, open).Action);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Unknown exposure and missing schedules never permit orders.</summary>
    [Fact]
    public void RejectsAmbiguity()
    {
        Assert.Equal(ActionKind.Wait, Cycle.Evaluate(Flat, Monday with
        {
            Account = "DU456"
        }).Action);
        Assert.Equal(ActionKind.Wait, Cycle.Evaluate(Flat, Monday with
        {
            Contract = 43
        }).Action);
        Assert.Equal(ActionKind.Wait, Cycle.Evaluate(Flat, Monday with
        {
            Position = 1
        }).Action);
        Assert.Equal(ActionKind.Wait, Cycle.Evaluate(Flat, Monday with
        {
            OtherExposure = true
        }).Action);
        Assert.Equal(ActionKind.Wait, Cycle.Evaluate(Flat, Monday with
        {
            Open = true
        }).Action);
        Assert.Throws<InvalidDataException>(() => Cycle.Evaluate(Flat, Monday with { Hours = "" }));
    }
}
