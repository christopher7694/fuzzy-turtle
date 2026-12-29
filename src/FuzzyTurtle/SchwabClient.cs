using System.Net;

namespace FuzzyTurtle;

internal sealed class SchwabClient
{
    private readonly HttpClient http;
    private readonly Uri origin;

    internal SchwabClient(HttpClient http, Uri origin)
    {
        if (!origin.IsAbsoluteUri || origin.Scheme != Uri.UriSchemeHttp || origin.Host != "127.0.0.1"
            || origin.AbsolutePath != "/" || origin.UserInfo.Length != 0 || origin.Query.Length != 0
            || origin.Fragment.Length != 0)
        {
            throw new ArgumentException("The example only connects to a local HTTP mock.", nameof(origin));
        }

        this.http = http;
        this.origin = origin;
    }

    internal async Task<decimal> GetPriceAsync()
    {
        Dictionary<string, QuoteResponse>? quotes = await http.GetFromJsonAsync<Dictionary<string, QuoteResponse>>(
            new Uri(origin, $"/marketdata/v1/quotes?symbols={MockBook.Symbol}"));
        return quotes?[MockBook.Symbol].Quote.LastPrice
            ?? throw new InvalidOperationException("The quote response was empty.");
    }

    internal async Task<decimal> GetSharesAsync()
    {
        AccountResponse? response = await http.GetFromJsonAsync<AccountResponse>(
            new Uri(origin, $"/trader/v1/accounts/{MockBook.Account}?fields=positions"));
        return response?.SecuritiesAccount is { AccountNumber: MockBook.Account } account
            ? account.Positions.Where(position => position.Instrument.Symbol == MockBook.Symbol)
                .Sum(position => position.LongQuantity)
            : throw new InvalidOperationException("The mock account response did not match.");
    }

    internal async Task<OrderResponse> PlaceOrderAsync(TradeAction action)
    {
        string instruction = action switch
        {
            TradeAction.Buy => "BUY",
            TradeAction.Sell => "SELL",
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
        OrderRequest order = new("NORMAL", "DAY", "MARKET", "SINGLE",
            [new OrderLeg(instruction, 1, new Instrument(MockBook.Symbol, "EQUITY"))]);
        using HttpResponseMessage response = await http.PostAsJsonAsync(
            new Uri(origin, $"/trader/v1/accounts/{MockBook.Account}/orders"), order);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode != HttpStatusCode.Created
            || response.Headers.Location is not Uri location
            || !int.TryParse(location.OriginalString.Split('/')[^1], out int id) || id <= 0)
        {
            throw new InvalidOperationException("The order response did not contain a valid order ID. Check the mock before retrying.");
        }

        OrderResponse? result = await http.GetFromJsonAsync<OrderResponse>(
            new Uri(origin, $"/trader/v1/accounts/{MockBook.Account}/orders/{id}"));
        return result ?? throw new InvalidOperationException("The order response was empty. Check the mock before retrying.");
    }
}
