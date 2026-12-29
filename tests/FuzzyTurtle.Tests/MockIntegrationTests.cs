using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Xunit;

namespace FuzzyTurtle.Tests;

public sealed class MockIntegrationTests
{
    [Fact]
    public async Task RunsBuyHoldAndSellOverHttp()
    {
        await using WebApplication app = MockSchwab.Create("http://127.0.0.1:0");
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        await app.StartAsync(cancellation);
        using HttpClientHandler handler = new()
        {
            AllowAutoRedirect = false,
            UseProxy = false
        };
        using HttpClient http = new(handler);
        Uri origin = new(app.Urls.Single());
        SchwabClient client = new(http, origin);

        string buy = await Program.RunStrategyAsync(origin);
        string hold = await StrategyRunner.RunOnceAsync(client);
        using HttpResponseMessage update = await http.PostAsJsonAsync(new Uri(origin, "/simulation/quote"), new QuoteUpdate(11), cancellation);
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        string sell = await StrategyRunner.RunOnceAsync(client);
        string afterSell = await StrategyRunner.RunOnceAsync(client);

        Assert.Contains("decision=Buy, order=1, status=FILLED, filled=1", buy, StringComparison.Ordinal);
        Assert.Contains("shares=1, decision=Hold", hold, StringComparison.Ordinal);
        Assert.Contains("decision=Sell, order=2, status=FILLED, filled=1", sell, StringComparison.Ordinal);
        Assert.Contains("shares=0, decision=Hold", afterSell, StringComparison.Ordinal);
        await app.StopAsync(cancellation);
    }

    [Fact]
    public async Task MockChecksOrderShapeAndReturnsLocation()
    {
        await using WebApplication app = MockSchwab.Create("http://127.0.0.1:0");
        CancellationToken cancellation = TestContext.Current.CancellationToken;
        await app.StartAsync(cancellation);
        using HttpClientHandler handler = new()
        {
            AllowAutoRedirect = false,
            UseProxy = false
        };
        using HttpClient http = new(handler);
        Uri origin = new(app.Urls.Single());
        Uri orders = new(origin, "/trader/v1/accounts/MOCK-ACCOUNT/orders");
        const string json = """
            {"session":"NORMAL","duration":"DAY","orderType":"MARKET","orderStrategyType":"SINGLE",
             "orderLegCollection":[{"instruction":"BUY","quantity":1,"instrument":{"symbol":"F","assetType":"EQUITY"}}]}
            """;
        using StringContent content = new(json, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await http.PostAsync(orders, content, cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("/trader/v1/accounts/MOCK-ACCOUNT/orders/1", response.Headers.Location?.OriginalString);

        using StringContent duplicate = new(json, Encoding.UTF8, "application/json");
        using HttpResponseMessage rejected = await http.PostAsync(orders, duplicate, cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        using HttpResponseMessage unknown = await http.GetAsync(new Uri(origin, "/trader/v1/accounts/OTHER"), cancellation);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using StringContent unknownContent = new(json, Encoding.UTF8, "application/json");
        using HttpResponseMessage unknownOrder = await http.PostAsync(
            new Uri(origin, "/trader/v1/accounts/OTHER/orders"), unknownContent, cancellation);
        Assert.Equal(HttpStatusCode.NotFound, unknownOrder.StatusCode);
        using StringContent invalidContent = new(json.Replace("MARKET", "LIMIT", StringComparison.Ordinal), Encoding.UTF8, "application/json");
        using HttpResponseMessage invalidOrder = await http.PostAsync(orders, invalidContent, cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, invalidOrder.StatusCode);
        using HttpResponseMessage missingOrder = await http.GetAsync(new Uri(origin, "/trader/v1/accounts/MOCK-ACCOUNT/orders/99"), cancellation);
        Assert.Equal(HttpStatusCode.NotFound, missingOrder.StatusCode);
        using HttpResponseMessage badQuote = await http.PostAsJsonAsync(new Uri(origin, "/simulation/quote"), new QuoteUpdate(0), cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, badQuote.StatusCode);
        using HttpResponseMessage badSymbol = await http.GetAsync(new Uri(origin, "/marketdata/v1/quotes?symbols=OTHER"), cancellation);
        Assert.Equal(HttpStatusCode.BadRequest, badSymbol.StatusCode);
        await app.StopAsync(cancellation);
    }

    [Theory]
    [InlineData("https://127.0.0.1")]
    [InlineData("http://example.com")]
    [InlineData("http://127.0.0.1/path")]
    [InlineData("http://127.0.0.1/?query=1")]
    [InlineData("http://127.0.0.1/#fragment")]
    [InlineData("http://user@127.0.0.1")]
    public void ClientRejectsNonMockOrigins(string address)
    {
        using HttpClient http = new();
        ArgumentException error = Assert.Throws<ArgumentException>(() => new SchwabClient(http, new Uri(address)));
        Assert.Contains("local HTTP mock", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MockAccountReflectsFilledOrders()
    {
        MockBook book = new();
        Assert.Empty(book.GetAccount().Positions);
        OrderRequest buy = new("NORMAL", "DAY", "MARKET", "SINGLE",
            [new OrderLeg("BUY", 1, new Instrument("F", "EQUITY"))]);
        Assert.Equal(1, book.PlaceOrder(buy));
        Position position = Assert.Single(book.GetAccount().Positions);
        Assert.Equal(new Instrument("F", "EQUITY"), position.Instrument);
        Assert.Equal(1, position.LongQuantity);
        Assert.Null(book.PlaceOrder(buy));
        Assert.Null(book.PlaceOrder(buy with
        {
            OrderLegCollection = []
        }));
        Assert.Null(book.PlaceOrder(buy with
        {
            OrderLegCollection = [new OrderLeg("SELL", 1, new Instrument("OTHER", "EQUITY"))]
        }));
    }
}
