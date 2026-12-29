namespace FuzzyTurtle;

internal static class MockSchwab
{
    internal static WebApplication Create(string url)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls(url);
        WebApplication app = builder.Build();
        MockBook book = new();

        app.MapGet("/marketdata/v1/quotes", (string symbols) =>
            symbols == MockBook.Symbol
                ? Results.Ok(new Dictionary<string, QuoteResponse> { [MockBook.Symbol] = new(new Quote(book.GetPrice())) })
                : Results.BadRequest());
        app.MapGet("/trader/v1/accounts/{account}", (string account) =>
            account == MockBook.Account
                ? Results.Ok(new AccountResponse(book.GetAccount()))
                : Results.NotFound());
        app.MapPost("/trader/v1/accounts/{account}/orders", (string account, OrderRequest order) =>
        {
            if (account != MockBook.Account)
            {
                return Results.NotFound();
            }

            int? id = book.PlaceOrder(order);
            return id is int value
                ? Results.Created($"/trader/v1/accounts/{MockBook.Account}/orders/{value}", (object?)null)
                : Results.BadRequest();
        });
        app.MapGet("/trader/v1/accounts/{account}/orders/{id:int}", (string account, int id) =>
        {
            OrderResponse? order = book.GetOrder(id);
            return account == MockBook.Account && order is not null ? Results.Ok(order) : Results.NotFound();
        });
        app.MapPost("/simulation/quote", (QuoteUpdate update) =>
            book.SetPrice(update.Price) ? Results.NoContent() : Results.BadRequest());
        return app;
    }
}

internal sealed class MockBook
{
    internal const string Account = "MOCK-ACCOUNT";
    internal const string Symbol = "F";
    private readonly Lock gate = new();
    private readonly Dictionary<int, OrderResponse> orders = [];
    private decimal price = 10;
    private int shares;

    internal decimal GetPrice()
    {
        lock (gate)
        {
            return price;
        }
    }

    internal bool SetPrice(decimal value)
    {
        if (value <= 0)
        {
            return false;
        }

        lock (gate)
        {
            price = value;
            return true;
        }
    }

    internal SecuritiesAccount GetAccount()
    {
        lock (gate)
        {
            Position[] positions = shares == 0 ? [] : [new(new Instrument(Symbol, "EQUITY"), shares)];
            return new SecuritiesAccount(Account, positions);
        }
    }

    internal int? PlaceOrder(OrderRequest order)
    {
        if (order is not
            {
                Session: "NORMAL", Duration: "DAY", OrderType: "MARKET", OrderStrategyType: "SINGLE",
                OrderLegCollection: [{ Quantity: 1, Instrument: { Symbol: Symbol, AssetType: "EQUITY" } }]
            })
        {
            return null;
        }

        lock (gate)
        {
            int next = (order.OrderLegCollection[0].Instruction, shares) switch
            {
                ("BUY", 0) => 1,
                ("SELL", 1) => 0,
                _ => -1
            };
            if (next < 0)
            {
                return null;
            }

            shares = next;
            int id = orders.Count + 1;
            orders.Add(id, new OrderResponse(id, "FILLED", 1));
            return id;
        }
    }

    internal OrderResponse? GetOrder(int id)
    {
        lock (gate)
        {
            return orders.GetValueOrDefault(id);
        }
    }
}
