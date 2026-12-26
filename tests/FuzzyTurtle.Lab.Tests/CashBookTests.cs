using FuzzyTurtle.Finance.Primitives;
using Xunit;

namespace FuzzyTurtle.Lab.Tests;

public sealed class CashBookTests
{
    private static readonly Request Rank = new("Rank", "X", 60, 10m, 1);
    private static readonly Request Slice = new("Slice", "X", 30, 10m, 2);
    private static readonly Request Timer = new("Timer", "Y", 35, 10m, 3);

    [Fact]
    public void EveryPairFitsButOnlyTwoAreFundedAcrossAllArrivalOrders()
    {
        Request[] requests = [Rank, Slice, Timer];
        foreach (Request first in requests)
        {
            foreach (Request second in requests.Except([first]))
            {
                Request last = requests.Except([first, second]).Single();
                CashBook pair = new(1000, 0);
                Assert.All(pair.Allocate([first, second]), d => Assert.True(d.Approved));

                CashBook book = new(1000, 0);
                Assert.Equal(
                    [new Decision(Rank, 1000, true), new Decision(Slice, 399, true), new Decision(Timer, 98, false)],
                    book.Allocate([first, second, last]));
                Assert.Equal(902, book.Committed);
                Assert.Equal(98, book.Available);
                Assert.Throws<KeyNotFoundException>(() => book["Timer"]);
            }
        }
    }

    [Fact]
    public void PriceAloneDoesNotCoverTheFee()
    {
        CashBook book = new(610, 10);
        Assert.Equal(new Decision(Rank, 600, false), Assert.Single(book.Allocate([Rank])));
        Assert.Equal(0, book.Committed);
    }

    [Fact]
    public void PriorityPrecedesNameAndExactBudgetIncludesTheFee()
    {
        CashBook book = new(700, 48);
        Assert.Equal(48, book.Reserve);
        Assert.Equal(
            [new Decision(Timer with { Priority = 0 }, 652, true), new Decision(Rank, 301, false),
                new Decision(Slice, 301, true)],
            book.Allocate([Rank, Timer with { Priority = 0 }, Slice]));
        Assert.Equal(0, book.Available);

        CashBook tied = new(601, 0);
        Assert.Equal(Rank, tied.Allocate([Slice with { Priority = 1 }, Rank])[0].Request);
    }

    [Fact]
    public void PartialFillsCancellationAndRedeliveryReconcile()
    {
        CashBook book = new(1000, 0);
        book.Allocate([Rank, Slice, Timer]);
        Execution first = new("E1", "Rank", 20, 9.98m);
        book.Fill(first);
        Assert.Equal(799.40m, book.Cash.Amount);
        Assert.Equal(701, book.Committed);
        book.RequestCancellation("Rank");
        Assert.Equal(98.40m, book.Available);
        book.Fill(new Execution("E2", "Rank", 5, 10));
        Assert.Equal(749.40m, book.Cash.Amount);
        Assert.Equal(651, book.Committed);
        Assert.Equal(35, book["Rank"].Pending);
        book.ConfirmCancellation("Rank");
        Assert.Equal(301, book.Committed);
        Assert.Equal(448.40m, book.Available);
        book.Fill(first with
        {
        });
        book.Fill(new Execution("E3", "Slice", 30, 10));
        Assert.Equal(0, book.Committed);
        Assert.Equal(new Money(448.40m, Currency.USD), book.Cash);
        Assert.Equal(25, book["Rank"].Shares);
        Assert.Equal(250.60m, book["Rank"].Cost);
        Assert.Equal(30, book["Slice"].Shares);
        Assert.Equal(301, book["Slice"].Cost);
        Assert.Equal(1009.40m, book.Cash.Amount + ((book["Rank"].Shares + book["Slice"].Shares) * 10.20m));
    }

    [Fact]
    public void CancelBeforeFirstFillReleasesFeeAndPreventsFutureFills()
    {
        CashBook book = new(700, 10);
        book.Allocate([Rank]);
        Assert.Equal("Cancellation was not requested",
            Assert.Throws<InvalidOperationException>(() => book.ConfirmCancellation("Rank")).Message);
        book.RequestCancellation("Rank");
        Assert.Equal(89, book.Available);
        book.ConfirmCancellation("Rank");
        Assert.Equal(690, book.Available);
        Assert.Throws<ArgumentOutOfRangeException>(() => book.Fill(new Execution("E", "Rank", 1, 10)));
    }

    [Fact]
    public void RejectsConflictingOrImpossibleFillsWithoutConsumingTheirIds()
    {
        CashBook book = new(601, 0);
        book.Allocate([Rank]);
        Execution e = new("E", "Rank", 60, 10);
        Assert.Throws<ArgumentException>(() => book.Fill(e with { Id = " " }));
        Assert.Throws<ArgumentOutOfRangeException>(() => book.Fill(e with { Shares = 61 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => book.Fill(e with { Shares = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => book.Fill(e with { Price = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => book.Fill(e with { Price = 10.01m }));
        book.Fill(e);
        Assert.Equal("Conflicting execution",
            Assert.Throws<InvalidOperationException>(() => book.Fill(e with { Shares = 1 })).Message);
        Assert.Equal(0, book.Available);
    }

    [Fact]
    public void RejectsInvalidInputsBeforeCommittingCash()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CashBook(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CashBook(1, 2));
        CashBook book = new(2000, 0);
        Assert.Throws<ArgumentException>(() => book.Allocate([Rank with { Owner = "" }]));
        Assert.Throws<ArgumentException>(() => book.Allocate([Rank with { Symbol = "" }]));
        Assert.Throws<ArgumentOutOfRangeException>(() => book.Allocate([Rank with { Limit = 0 }]));
        Assert.Throws<ArgumentOutOfRangeException>(() => book.Allocate([Rank with { Shares = 0 }]));
        Assert.StartsWith("Duplicate strategy", Assert.Throws<ArgumentException>("proposals",
            () => book.Allocate([Rank, Rank])).Message, StringComparison.Ordinal);
        Assert.Equal(2000, book.Available);
        Assert.Throws<OverflowException>(() => book.Allocate([Rank, Slice with { Limit = decimal.MaxValue }]));
        Assert.Equal(2000, book.Available);
        book.Allocate([Rank]);
        Assert.Throws<ArgumentException>(() => book.Allocate([Rank]));
    }
}
