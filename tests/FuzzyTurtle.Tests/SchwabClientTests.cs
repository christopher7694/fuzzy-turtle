using System.Net;
using System.Text;
using Xunit;

namespace FuzzyTurtle.Tests;

public sealed class SchwabClientTests
{
    [Fact]
    public async Task RejectsMissingQuoteAndWrongAccount()
    {
        using HttpClient http = new(new ReplyHandler(_ => Reply(HttpStatusCode.OK)));
        SchwabClient client = new(http, new Uri("http://127.0.0.1:5088"));
        InvalidOperationException quote = await Assert.ThrowsAsync<InvalidOperationException>(client.GetPriceAsync);
        Assert.Contains("quote response was empty", quote.Message, StringComparison.Ordinal);
        InvalidOperationException account = await Assert.ThrowsAsync<InvalidOperationException>(client.GetSharesAsync);
        Assert.Contains("account response did not match", account.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectsInvalidActionAndFailedSubmission()
    {
        using HttpClient http = new(new ReplyHandler(_ => Reply(HttpStatusCode.BadRequest)));
        SchwabClient client = new(http, new Uri("http://127.0.0.1:5088"));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.PlaceOrderAsync(TradeAction.Hold));
        await Assert.ThrowsAsync<HttpRequestException>(() => client.PlaceOrderAsync(TradeAction.Buy));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "/orders/1")]
    [InlineData(HttpStatusCode.Created, null)]
    [InlineData(HttpStatusCode.Created, "/orders/not-an-id")]
    [InlineData(HttpStatusCode.Created, "/orders/0")]
    public async Task RejectsUncertainOrderIds(HttpStatusCode status, string? location)
    {
        using HttpClient http = new(new ReplyHandler(_ => Reply(status, location)));
        SchwabClient client = new(http, new Uri("http://127.0.0.1:5088"));
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.PlaceOrderAsync(TradeAction.Buy));
        Assert.Contains("valid order ID", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReportsMissingOrderAfterSubmission()
    {
        using HttpClient http = new(new ReplyHandler(request =>
            request.Method == HttpMethod.Post
                ? Reply(HttpStatusCode.Created, "/orders/1")
                : Reply(HttpStatusCode.OK)));
        SchwabClient client = new(http, new Uri("http://127.0.0.1:5088"));
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.PlaceOrderAsync(TradeAction.Sell));
        Assert.Contains("order response was empty", error.Message, StringComparison.Ordinal);
    }

    private static HttpResponseMessage Reply(HttpStatusCode status, string? location = null)
    {
        HttpResponseMessage response = new(status)
        {
            Content = new StringContent("null", Encoding.UTF8, "application/json")
        };
        if (location is not null)
        {
            response.Headers.Location = new Uri(location, UriKind.Relative);
        }

        return response;
    }

    private sealed class ReplyHandler(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(reply(request));
        }
    }
}
