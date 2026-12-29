namespace FuzzyTurtle;

internal sealed record Instrument(string Symbol, string AssetType);

internal sealed record OrderLeg(string Instruction, int Quantity, Instrument Instrument);

internal sealed record OrderRequest(
    string Session,
    string Duration,
    string OrderType,
    string OrderStrategyType,
    OrderLeg[] OrderLegCollection);

internal sealed record Position(Instrument Instrument, decimal LongQuantity);

internal sealed record SecuritiesAccount(string AccountNumber, Position[] Positions);

internal sealed record AccountResponse(SecuritiesAccount SecuritiesAccount);

internal sealed record Quote(decimal LastPrice);

internal sealed record QuoteResponse(Quote Quote);

internal sealed record OrderResponse(int OrderId, string Status, decimal FilledQuantity);

internal sealed record QuoteUpdate(decimal Price);
