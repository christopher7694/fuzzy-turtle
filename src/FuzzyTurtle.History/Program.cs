using System.Net.Sockets;

namespace FuzzyTurtle.InteractiveBrokers;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        try
        {
            if (args is ["--update", string path, string start, string end])
            {
                ImportRange update = ImportRange.Parse([start, end], DateTimeOffset.UtcNow);
                return await HistoryUpdate.RunAsync(path, update, DownloadAsync, Console.Error);
            }

            ImportRange range = ImportRange.Parse(args, DateTimeOffset.UtcNow);
            (HistoricalSchedule schedule, IReadOnlyList<HistoricalBar> bars) = await DownloadAsync(range);
            bool complete = range.Report(schedule, bars, Console.Error);
            HistoryUpdate.ConvertBars(range, bars).Write(Console.Out);
            return complete ? 0 : 2;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or FormatException
            or OverflowException or UnauthorizedAccessException or IOException or InvalidDataException or SocketException or TimeoutException
            or TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static async Task<(HistoricalSchedule, IReadOnlyList<HistoricalBar>)> DownloadAsync(ImportRange range)
    {
        TimeSpan timeout = TimeSpan.FromSeconds(45);
        await using IbkrClient client = await IbkrClient.ConnectAsync(37, timeout);
        IbkrContract spy = await client.ResolveContractAsync(new Stock("SPY", "USD", "ARCA"), timeout);
        HistoricalSchedule schedule = await client.GetHistoricalScheduleAsync(spy, range.End, range.Days, timeout);
        IReadOnlyList<HistoricalBar> bars = await client.GetHistoricalRangeAsync(spy, range.Start, range.End, timeout);
        return (schedule, bars);
    }
}
