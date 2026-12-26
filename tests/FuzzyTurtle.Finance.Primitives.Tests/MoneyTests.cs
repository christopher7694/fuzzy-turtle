using FsCheck;
using FsCheck.Fluent;
using Xunit;

namespace FuzzyTurtle.Finance.Primitives.Tests;

public sealed class MoneyTests
{
    [Fact]
    public void ConstructionRequiresCurrencyAndPreservesSuppliedAmount()
    {
        Assert.Throws<ArgumentNullException>("currency", () => new Money(0m, null!));
        Money amount = new(-0.71429382m, Currency.USD);
        Assert.Equal(-0.71429382m, amount.Amount);
        Assert.Same(Currency.USD, amount.Currency);
        Assert.Equal("-0.71429382 USD", amount.ToString());
    }

    [Fact]
    public void EqualityUsesNumericValueAndCurrencyEvenAtZero()
    {
        Money first = new(5m, Currency.USD);
        Money second = new(5.0000m, Currency.USD);
        Assert.True(first == second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.True(first != new Money(5.0001m, Currency.USD));
        Assert.NotEqual(first, new Money(5m, Currency.USDT));
        Assert.NotEqual(new Money(0m, Currency.USD), new Money(0m, Currency.EUR));
    }

    [Fact]
    public void CommissionCalculationRetainsFractionalCents()
    {
        Money perShare = new(0.0035m, Currency.USD);
        Money fee = 137 * perShare;
        Money gross = new(100m, Currency.USD);

        Assert.Equal(new Money(0.4795m, Currency.USD), fee);
        Assert.Equal(fee, perShare * 137);
        Assert.Equal(new Money(99.5205m, Currency.USD), gross - fee);
        Assert.Equal(new Money(100.4795m, Currency.USD), gross + fee);
        Assert.Equal(gross, +gross);
        Assert.Equal(new Money(-100m, Currency.USD), -gross);
        Assert.Equal(100m, gross.Amount);
    }

    [Fact]
    public void ScalarDivisionPreservesCurrencyAndRatioCancelsIt()
    {
        Money amount = new(5m, Currency.BTC);
        Assert.Equal(new Money(2.5m, Currency.BTC), amount / 2m);
        Assert.Equal(2.5m, amount / new Money(2m, Currency.BTC));
        Assert.Equal(0.3333333333333333333333333333m, (new Money(1m, Currency.USD) / 3m).Amount);
    }

    [Fact]
    public void OrderingIsNumericWithinEachCurrency()
    {
        Money lower = new(-1m, Currency.JPY);
        Money upper = new(0m, Currency.JPY);
        Money equal = new(0.00m, Currency.JPY);
        Assert.True(lower < upper);
        Assert.True(upper > lower);
        Assert.True(lower <= upper);
        Assert.True(upper >= lower);
        Assert.False(upper < equal);
        Assert.False(upper > equal);
        Assert.True(upper <= equal);
        Assert.True(upper >= equal);
        Assert.False(upper <= lower);
        Assert.False(lower >= upper);
    }

    [Fact]
    public void MixedCurrenciesAreRejectedEvenWhenBothAmountsAreZero()
    {
        Money usd = new(0m, Currency.USD);
        Money eur = new(0m, Currency.EUR);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => usd + eur);
        Assert.Contains("USD", error.Message, StringComparison.Ordinal);
        Assert.Contains("EUR", error.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => usd - eur);
        Assert.Throws<InvalidOperationException>(() => usd / eur);
        Assert.Throws<InvalidOperationException>(() => usd < eur);
        Assert.Throws<InvalidOperationException>(() => usd > eur);
        Assert.Throws<InvalidOperationException>(() => usd <= eur);
        Assert.Throws<InvalidOperationException>(() => usd >= eur);
    }

    [Fact]
    public void ArithmeticRejectsMissingOperands()
    {
        Money one = new(1m, Currency.CAD);
        Money missing = null!;
        Assert.Throws<ArgumentNullException>(() => +missing);
        Assert.Throws<ArgumentNullException>(() => -missing);
        Assert.Throws<ArgumentNullException>(() => missing + one);
        Assert.Throws<ArgumentNullException>(() => one + missing);
        Assert.Throws<ArgumentNullException>(() => missing * 2m);
        Assert.Throws<ArgumentNullException>(() => 2m * missing);
        Assert.Throws<ArgumentNullException>(() => missing / 2m);
    }

    [Fact]
    public void ArithmeticPropagatesDecimalFailures()
    {
        Money max = new(decimal.MaxValue, Currency.USD);
        Money zero = new(0m, Currency.USD);
        Assert.Throws<OverflowException>(() => max + max);
        Assert.Throws<OverflowException>(() => max * 2m);
        Assert.Throws<DivideByZeroException>(() => max / 0m);
        Assert.Throws<DivideByZeroException>(() => max / zero);
    }

    [Fact]
    public void AddingAndReversingWholeCentEntriesRestoresTheBalance()
    {
        Prop.ForAll<int, int>((balanceCents, entryCents) =>
        {
            Money balance = new(balanceCents / 100m, Currency.USD);
            Money entry = new(entryCents / 100m, Currency.USD);
            return balance + entry - entry == balance;
        }).QuickCheckThrowOnFailure();
    }
}
