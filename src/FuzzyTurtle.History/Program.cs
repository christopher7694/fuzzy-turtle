using System.Net.Sockets;

namespace FuzzyTurtle.InteractiveBrokers;

internal static class Program
{
    private static async Task<int> Main()
    {
        try
        {
            History history = await DownloadAsync();
            history.Write(Console.Out);
            return 0;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or FormatException
            or OverflowException or IOException or InvalidDataException or SocketException or TimeoutException)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static async Task<History> DownloadAsync()
    {
        // Keep the request outside the recent-data subscription window.
        DateTimeOffset cutoff = DateTimeOffset.UtcNow.AddMinutes(-20);
        TimeSpan timeout = TimeSpan.FromSeconds(45);
        await using IbkrClient client = await IbkrClient.ConnectAsync(37, timeout);
        IbkrContract spy = await client.ResolveContractAsync(new Stock("SPY", "USD", "ARCA"), timeout);
        IReadOnlyList<HistoricalBar> bars = await client.GetHistoricalBarsAsync(spy, cutoff, 5, timeout);

        History history = new(cutoff);
        foreach (HistoricalBar bar in bars)
        {
            history.Add(bar.Start, bar.Open, bar.High, bar.Low, bar.Close, bar.Volume);
        }

        return history;
    }
}
