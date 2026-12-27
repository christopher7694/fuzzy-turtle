using Xunit;

namespace FuzzyTurtle.Lab.Tests;

public sealed class ReplayTests
{
    private static readonly Settings All = new(1500, 0, 60, 30, 35, 5);
    private static readonly Observation Start = new(0, new Quote(8, 9, 80), new Quote(9, 10, 80));
    private static readonly Observation Signal = new(1, new Quote(9, 10, 80), new Quote(9, 10, 80));
    private static readonly Observation First = new(2, new Quote(9, 9.98m, 20), new Quote(8, 9, 10));
    private static readonly Observation Next = new(6, new Quote(10, 10, 65), new Quote(9, 10, 20));
    private static readonly Observation Exit = new(7, new Quote(10.20m, 11, 100), new Quote(11, 12, 40));

    [Fact]
    public void PartialOrdersShareOneOfferAndExpireWithoutUsingTheSignalRow()
    {
        Report report = Replay.Run(All with
        {
            Cash = 1000
        }, [Start, Signal, First, Next, Exit]);
        Assert.Equal(
            [new Decision(new Request("Rank", "X", 60, 10, 1), 1000, true),
             new Decision(new Request("Slice", "X", 30, 10, 2), 399, true),
             new Decision(new Request("Timer", "Y", 35, 10, 3), 98, false)], report.Decisions);
        Assert.Equal(
            [new Trade(2, "Rank", "X", 20, 9.98m, 1),
             new Trade(6, "Rank", "X", 40, 10, 0),
             new Trade(6, "Slice", "X", 25, 10, 1)], report.Trades);
        Assert.Equal(
            [new Result("Rank", "X", 60, 600.60m, 0, 10.20m, 0),
             new Result("Slice", "X", 25, 251, 0, 10.20m, 5)], report.Positions);
        Assert.Equal(148.40m, report.Cash);
        Assert.Equal(1015.40m, report.Equity);
        Assert.Equal(15.40m, report.Positions.Sum(p => p.Gain));
    }

    [Fact]
    public void TraceExplainsPriorityPriceAndReleasedCommitments()
    {
        Report report = Replay.Run(All with
        {
            Cash = 1000
        }, [Start, Signal, First, Next, Exit]);
        Assert.Equal(
            [
                new Step(1, "Account", "Reserve orders", null, 1000, 902, 98),
                new Step(2, "Rank", "Buy 20", 0, 799.40m, 701, 98.40m),
                new Step(2, "Slice", "No size left", 0, 799.40m, 701, 98.40m),
                new Step(6, "Rank", "Buy 40", 25, 399.40m, 301, 98.40m),
                new Step(6, "Slice", "Buy 25", 0, 148.40m, 50, 98.40m),
                new Step(7, "Slice", "Above limit", 100, 148.40m, 50, 98.40m),
                new Step(7, "Slice", "Expire 5", null, 148.40m, 0, 148.40m)
            ], report.Trace);
    }

    [Fact]
    public void TimerExitsOnceAtTheFirstEligibleBidAndCancelsTheRest()
    {
        Observation later = new(16, new Quote(8, 9, 0), new Quote(9, 9, 70));
        Report report = Replay.Run(All, [Start, Signal, First, Next, Exit, later]);
        Assert.Equal(
            [new Trade(2, "Timer", "Y", 10, 9, 1),
             new Trade(6, "Timer", "Y", 20, 10, 0),
             new Trade(7, "Timer", "Y", -30, 11, 1)], report.Trades.Where(t => t.Owner == "Timer"));
        Result timer = report.Positions.Single(p => p.Owner == "Timer");
        Assert.Equal(new Result("Timer", "Y", 0, 291, 329, 9, 5), timer);
        Assert.Equal(38, timer.Gain);
        Assert.Equal("Sell 30, cancel 5", report.Trace.Single(step => step.Minute == 7 && step.Owner == "Timer").Action);
        Assert.DoesNotContain(report.Trace, step => step.Minute > 7 && step.Owner == "Timer");
        Assert.Equal(report.Equity - 1500, report.Positions.Sum(p => p.Gain));
    }

    [Fact]
    public void RankingUsesRelativeChangeAndBreaksTiesInFavorOfX()
    {
        Settings rank = All with
        {
            Slice = 0,
            Timer = 0
        };
        Observation highY = Signal with
        {
            Y = new Quote(11, 12, 10)
        };
        Report y = Replay.Run(rank, [Start, highY, First]);
        Assert.Equal(new Request("Rank", "Y", 60, 12, 1), Assert.Single(y.Decisions).Request);
        Assert.Equal(8, Assert.Single(y.Positions).Mark);
        Observation smallerX = Signal with
        {
            X = new Quote(9, 9.50m, 10)
        };
        Report x = Replay.Run(rank, [Start, smallerX, First]);
        Assert.Equal("X", Assert.Single(x.Decisions).Request.Symbol);
        Assert.Empty(x.Trades);
        Observation tie = Start with
        {
            Minute = 1
        };
        Assert.Equal("X", Assert.Single(Replay.Run(rank, [Start, tie, First]).Decisions).Request.Symbol);
        Assert.Empty(Replay.Run(rank with
        {
            Rank = 0
        }, [Start, Signal, First]).Decisions);
    }

    [Fact]
    public void EachStrategyCanRunAloneAndTheTimerWaitsForItsFirstFill()
    {
        Settings timer = All with
        {
            Rank = 0,
            Slice = 0
        };
        Observation empty = First with
        {
            Y = new Quote(10, 10, 0)
        };
        Report report = Replay.Run(timer, [Start, Signal, empty, Next, Exit]);
        Assert.Equal(new Trade(6, "Timer", "Y", 20, 10, 1), Assert.Single(report.Trades));
        Assert.Equal(20, Assert.Single(report.Positions).Shares);
        Settings slice = All with
        {
            Rank = 0,
            Timer = 0
        };
        Assert.Equal("Slice", Assert.Single(Replay.Run(slice, [Start, Signal, First]).Trades).Owner);
    }

    [Fact]
    public void TimerUsesTheNextObservedBidAcrossAGap()
    {
        Settings timer = All with
        {
            Rank = 0,
            Slice = 0
        };
        Report report = Replay.Run(timer, [Start, Signal, First, Exit with { Minute = 9 }]);
        Assert.Equal(new Trade(9, "Timer", "Y", -10, 11, 1), report.Trades[^1]);
        Assert.Equal(25, Assert.Single(report.Positions).Expired);
    }

    [Fact]
    public void InvalidHistoryAndDurationAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Replay.Run(All, [Start, Signal]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Replay.Run(All with { HoldMinutes = 0 }, [Start, Signal, First]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Replay.Run(All, [Start, Start, First]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Replay.Run(All, [Start, Signal, Signal]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Replay.Run(All, [Start, Signal, First, Signal]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Replay.Run(All, [Start with { Minute = -1 }, Signal, First]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Replay.Run(All, [Start with { X = new Quote(0, 1, 1) }, Signal, First]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Replay.Run(All, [Start, Signal with { Y = new Quote(2, 1, 1) }, First]));
        Assert.Throws<ArgumentOutOfRangeException>("Size", () => Replay.Run(All, [Start with { X = new Quote(1, 1, -1) }, Signal, First]));
    }

    [Fact]
    public void AOneShareExitCanConsumeAllProceedsInFees()
    {
        CashBook book = new(2, 0);
        book.Allocate([new Request("A", "X", 1, 1, 0)]);
        Assert.Throws<ArgumentOutOfRangeException>(() => book.Close("A", 1));
        book.Fill(new Execution("buy", "A", 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => book.Close("A", 0));
        book.Close("A", 1);
        Assert.Equal(0, book.Cash.Amount);
        Assert.Equal(0, book["A"].Shares);
        Assert.Throws<ArgumentOutOfRangeException>(() => book.Close("A", 1));
    }
}
