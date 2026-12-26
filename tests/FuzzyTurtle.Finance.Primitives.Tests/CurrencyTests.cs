using System.Reflection;
using FsCheck;
using FsCheck.Fluent;
using Xunit;

namespace FuzzyTurtle.Finance.Primitives.Tests;

public sealed class CurrencyTests
{
    private static readonly string[] ExpectedCodes =
    [
        "AUD", "BTC", "CAD", "CHF", "DEM", "ETH", "EUR", "GBP", "JPY",
        "NOK", "NZD", "SEK", "USD", "USDC", "USDT", "XAG", "XAU"
    ];

    [Fact]
    public void CatalogMatchesTheApprovedCodesAndPublicProperties()
    {
        Assert.Equal(ExpectedCodes, Currency.All.Select(currency => currency.Code));
        PropertyInfo[] properties = [.. typeof(Currency).GetProperties()
            .Where(property => property.PropertyType == typeof(Currency))
            .OrderBy(property => property.Name, StringComparer.Ordinal)];

        Assert.Equal(ExpectedCodes, properties.Select(property => property.Name));
        foreach (PropertyInfo property in properties)
        {
            Assert.Same(property.GetValue(null), Currency.Parse(property.Name));
        }
    }

    [Fact]
    public void CatalogCannotBeModifiedThroughACollectionCast()
    {
        if (Currency.All is IList<Currency> list)
        {
            Assert.Throws<NotSupportedException>(() => list[0] = Currency.USD);
        }
    }

    [Fact]
    public void EveryCodeRoundTripsToItsSharedInstance()
    {
        foreach (Currency currency in Currency.All)
        {
            Assert.Equal(currency.Code, currency.ToString());
            Assert.Same(currency, Currency.Parse(currency.ToString()));
            Assert.True(Currency.TryParse(currency.Code, out Currency? parsed));
            Assert.Same(currency, parsed);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("usd")]
    [InlineData("Usd")]
    [InlineData(" USD")]
    [InlineData("USD ")]
    [InlineData("U SD")]
    [InlineData("USD\0")]
    [InlineData("ＵＳＤ")]
    [InlineData("UDS")]
    [InlineData("XBT")]
    [InlineData("840")]
    [InlineData("XXX")]
    [InlineData("$")]
    public void NoncanonicalInputFailsWithoutNormalization(string input)
    {
        FormatException error = Assert.Throws<FormatException>(() => Currency.Parse(input));
        Assert.Contains("currency", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(Currency.TryParse(input, out Currency? result));
        Assert.Null(result);
    }

    [Fact]
    public void MissingInputDoesNotProduceACurrency()
    {
        Assert.Throws<ArgumentNullException>("input", () => Currency.Parse(null!));
        Assert.False(Currency.TryParse(null, out Currency? result));
        Assert.Null(result);
    }

    [Fact]
    public void OnlyExactCatalogMembersCanBeParsed()
    {
        Prop.ForAll<string>(input =>
        {
            bool expected = ExpectedCodes.Contains(input, StringComparer.Ordinal);
            bool success = Currency.TryParse(input, out Currency? currency);
            return success == expected && (expected ? currency?.Code == input : currency is null);
        }).QuickCheckThrowOnFailure();
    }

    [Fact]
    public void EqualityAgreesAcrossAllPairsAndTriples()
    {
        foreach (Currency left in Currency.All)
        {
            Assert.Equal(StringComparer.Ordinal.GetHashCode(left.Code), left.GetHashCode());
            foreach (Currency right in Currency.All)
            {
                bool same = StringComparer.Ordinal.Equals(left.Code, right.Code);
                Assert.Equal(same, left == right);
                Assert.Equal(!same, left != right);
                Assert.Equal(same, left.Equals(right));
                Assert.Equal(same, left.Equals((object)right));
                Assert.Equal(same, EqualityComparer<Currency>.Default.Equals(left, right));
                Assert.Equal(left == right, right == left);

                foreach (Currency third in Currency.All)
                {
                    if (left == right && right == third)
                    {
                        Assert.Equal(left, third);
                    }
                }
            }
        }
    }

    [Fact]
    public void EqualityHandlesMissingAndUnrelatedValues()
    {
        Currency? missing = null;
        Assert.True(missing == null);
        Assert.False(Currency.USD == missing);
        Assert.True(missing != Currency.USD);
        Assert.False(Currency.USD.Equals(missing));
        Assert.False(Currency.USD.Equals((object)"USD"));
    }
}
