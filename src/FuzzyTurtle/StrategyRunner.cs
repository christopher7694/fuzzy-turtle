using static System.FormattableString;

namespace FuzzyTurtle;

internal static class StrategyRunner
{
    internal static async Task<string> RunOnceAsync(SchwabClient client)
    {
        decimal price = await client.GetPriceAsync();
        decimal shares = await client.GetSharesAsync();
        TradeAction action = Strategy.Decide(price, shares);
        if (action == TradeAction.Hold)
        {
            return Invariant($"F price={price}, shares={shares}, decision=Hold.");
        }

        OrderResponse order = await client.PlaceOrderAsync(action);
        return Invariant($"F price={price}, shares={shares}, decision={action}, order={order.OrderId}, status={order.Status}, filled={order.FilledQuantity}.");
    }
}
