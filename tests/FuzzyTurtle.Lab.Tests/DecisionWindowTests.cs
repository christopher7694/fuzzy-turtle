using Xunit;

namespace FuzzyTurtle.Lab.Tests;

public sealed class DecisionWindowTests
{
    private static readonly Request Rank = new("Rank", "X", 60, 10, 1);
    private static readonly Request Slice = new("Slice", "X", 30, 10, 2);
    private static readonly Request Timer = new("Timer", "Y", 35, 10, 3);

    [Fact]
    public void AllArrivalOrdersProduceTheSameDecisions()
    {
        Arrival a = new(1, Rank);
        Arrival b = new(2, Slice);
        Arrival c = new(3, Timer);
        Arrival[][] permutations = [[a, b, c], [a, c, b], [b, a, c], [b, c, a], [c, a, b], [c, b, a]];
        Decision[] expected = [new(Rank, 1000, true), new(Slice, 399, true), new(Timer, 98, false)];
        foreach (Arrival[] arrivals in permutations)
        {
            CashBook book = new(1000, 0);
            WindowResult result = DecisionWindow.Decide(book, 3, arrivals);
            Assert.Equal(expected, result.Decisions);
            Assert.Empty(result.Late);
            Assert.Equal(98, book.Available);
        }
    }

    [Fact]
    public void TiesUseOrdinalOwnerAndTheCutoffIsInclusive()
    {
        CashBook book = new(601, 0);
        Request alpha = Rank with
        {
            Owner = "Alpha"
        };
        Request beta = Rank with
        {
            Owner = "Beta"
        };
        Arrival late = new(11, Timer with
        {
            Priority = 0
        });
        WindowResult result = DecisionWindow.Decide(book, 10, [late, new(9, beta), new(10, alpha)]);
        Assert.Equal(new Decision[] { new(alpha, 601, true), new(beta, 0, false) }, result.Decisions);
        Assert.Equal(new[] { late }, result.Late);
    }

    [Fact]
    public void DeniedRequestsNeedFreshSubmissionAfterCashReturns()
    {
        CashBook book = new(601, 0);
        WindowResult first = DecisionWindow.Decide(book, 1, [new(0, Rank), new(1, Slice)]);
        Assert.False(first.Decisions[1].Approved);
        book.RequestCancellation("Rank");
        book.ConfirmCancellation("Rank");
        Assert.Equal(601, book.Available);
        Assert.Empty(DecisionWindow.Decide(book, 2, []).Decisions);
        Assert.Equal(601, book.Available);
        WindowResult next = DecisionWindow.Decide(book, 3, [new(3, Slice)]);
        Assert.Equal(new Decision(Slice, 601, true), Assert.Single(next.Decisions));
        Assert.Equal(300, book.Available);
    }

    [Fact]
    public void LateRequestsAreReportedInTimeThenOrdinalOrder()
    {
        CashBook book = new(1000, 0);
        Arrival a = new(12, Rank with
        {
            Owner = "Alpha"
        });
        Arrival b = new(12, Slice with
        {
            Owner = "Beta"
        });
        Arrival c = new(11, Timer);
        WindowResult result = DecisionWindow.Decide(book, 10, [b, a, c]);
        Assert.Equal(new[] { c, a, b }, result.Late);
        Assert.Empty(result.Decisions);
        Assert.Equal(1000, book.Available);
    }

    [Fact]
    public void OwnersAreCaseSensitive()
    {
        CashBook book = new(1000, 0);
        WindowResult result = DecisionWindow.Decide(book, 1,
            [new(0, Slice with { Owner = "rank" }), new(1, Rank)]);
        Assert.Equal(2, result.Decisions.Count);
        Assert.All(result.Decisions, d => Assert.True(d.Approved));
    }

    [Fact]
    public void InvalidWindowsLeaveCashUncommitted()
    {
        CashBook book = new(1000, 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => DecisionWindow.Decide(book, -1, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => DecisionWindow.Decide(book, 1, [new(-1, Rank)]));
        Assert.StartsWith("Duplicate strategy in window", Assert.Throws<ArgumentException>("arrivals",
            () => DecisionWindow.Decide(book, 1, [new(0, Rank), new(2, Rank)])).Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => DecisionWindow.Decide(book, 1, [null!]));
        Assert.Throws<ArgumentNullException>(() => DecisionWindow.Decide(book, 1, [new(0, null!)]));
        Assert.Throws<ArgumentException>("arrival.Request.Owner",
            () => DecisionWindow.Decide(book, 1, [new(2, Rank with { Owner = "" })]));
        Assert.Equal(1000, book.Available);
    }
}
