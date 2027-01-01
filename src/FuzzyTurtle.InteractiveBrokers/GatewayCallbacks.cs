using IBApi;

namespace FuzzyTurtle.InteractiveBrokers;

internal sealed class GatewayCallbacks : DefaultEWrapper
{
    internal ContractRequests Contracts { get; } = new();

    public override void contractDetails(int reqId, ContractDetails contractDetails)
    {
        Contracts.Add(reqId, contractDetails.Contract);
    }

    public override void contractDetailsEnd(int reqId)
    {
        Contracts.Complete(reqId);
    }

    private bool paper;
    private bool receivedId;

    internal TaskCompletionSource Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Exception? Failure
    {
        get; private set;
    }

    public override void nextValidId(int orderId)
    {
        receivedId = true;
        CompleteIfReady();
    }

    public override void managedAccounts(string accountsList)
    {
        string[] accounts = accountsList?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (accounts.Length == 0 || !accounts.All(account => account.StartsWith("DU", StringComparison.Ordinal)))
        {
            Failure = new InvalidOperationException("Expected only paper accounts.");
            return;
        }

        paper = true;
        CompleteIfReady();
    }

    private void CompleteIfReady()
    {
        if (receivedId && paper)
        {
            Ready.TrySetResult();
        }
    }

    public override void error(int id, long errorTime, int errorCode, string errorMsg, string advancedOrderRejectJson)
    {
        if (id > 0 && Ready.Task.IsCompletedSuccessfully)
        {
            Contracts.Fail(id, errorCode);
        }
        else if (errorCode is not (2104 or 2106 or 2107 or 2108 or 2158))
        {
            Failure = new IOException($"Gateway error {errorCode}.");
        }
    }
}
