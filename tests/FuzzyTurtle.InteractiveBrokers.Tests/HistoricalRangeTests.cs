using System.Globalization;
using System.Net.Sockets;
using Xunit;
using Wire = IBApi.protobuf;

namespace FuzzyTurtle.InteractiveBrokers.Tests;

public sealed partial class GatewayTests
{
    private static readonly DateTimeOffset RangeStart = Cutoff.AddDays(-5);

    private sealed class PageProgress : IProgress<DateTimeOffset>
    {
        internal List<DateTimeOffset> Ends { get; } = [];

        public void Report(DateTimeOffset value)
        {
            Ends.Add(value);
        }
    }

    private sealed class PageDelay(CancellationToken expectedToken)
    {
        private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource resume = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Task PauseAsync(TimeSpan interval, CancellationToken token)
        {
            Assert.Equal(TimeSpan.FromSeconds(1), interval);
            Assert.Equal(expectedToken, token);
            started.SetResult();
            return resume.Task.WaitAsync(token);
        }

        internal async Task WaitForPauseAsync(NetworkStream stream, Task result)
        {
            if (await Task.WhenAny(started.Task, result).WaitAsync(expectedToken) == result)
            {
                await result;
                Assert.Fail("The range completed before the page delay.");
            }

            Assert.False(stream.DataAvailable);
        }

        internal void Resume()
        {
            resume.SetResult();
        }
    }

    private static async Task<int> RangeRequestAsync(NetworkStream stream, Task result, string end = "20260104-21:00:00")
    {
        Task<int> request = HistoryRequestAsync(stream, end: end, duration: "5 D");
        if (await Task.WhenAny(request, result) == result)
        {
            // End the pending peer read before surfacing the original range failure.
            await stream.DisposeAsync();
            await Record.ExceptionAsync(() => request);
            await result;
            Assert.Fail($"The range completed before requesting the page ending at {end}.");
        }

        return await request;
    }

    private static Task AdvanceAsync(TimeSpan interval, CancellationToken token)
    {
        Assert.Equal(TimeSpan.FromSeconds(1), interval);
        token.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    private static Wire.HistoricalDataBar Observation(DateTimeOffset start, double close = 10)
    {
        return new Wire.HistoricalDataBar
        {
            Date = start.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            Close = close
        };
    }

    private static async Task PageAsync(NetworkStream stream, int id, params Wire.HistoricalDataBar[] observations)
    {
        Wire.HistoricalData page = new()
        {
            ReqId = id
        };
        page.HistoricalDataBars.AddRange(observations);
        await SendAsync(stream, 17, page);
        await HistoryEndAsync(stream, id);
    }

    /// <summary>Clip each page, merge identical overlap and preserve gaps in ascending time order.</summary>
    [Fact(Timeout = 10000)]
    public async Task MergesOverlappingPages()
    {
        await RunAsync(async (client, stream) =>
        {
            PageProgress progress = new();
            PageDelay delay = new(TestContext.Current.CancellationToken);
            Task<IReadOnlyList<HistoricalBar>> result = client.GetHistoricalRangeAsync(
                StockContract, RangeStart, Cutoff, Limit, delay.PauseAsync, progress, TestContext.Current.CancellationToken);
            int first = await RangeRequestAsync(stream, result);
            DateTimeOffset boundary = Cutoff.AddDays(-1);
            Wire.HistoricalDataBar shared = Observation(boundary.AddMinutes(-5));
            await PageAsync(stream, first, shared, Observation(RangeStart.AddMinutes(-5)), Observation(RangeStart),
                Observation(boundary, 12));
            await delay.WaitForPauseAsync(stream, result);
            delay.Resume();
            int second = await RangeRequestAsync(stream, result, "20260105-21:00:00");
            Assert.NotEqual(first, second);
            await PageAsync(stream, second, Observation(Cutoff), Observation(Cutoff.AddMinutes(-5)), shared,
                Observation(boundary), Observation(Cutoff.AddMinutes(-1)));
            IReadOnlyList<HistoricalBar> bars = await result;
            Assert.Equal([RangeStart, boundary.AddMinutes(-5), boundary, Cutoff.AddMinutes(-5)], bars.Select(bar => bar.Start));
            Assert.All(bars, bar => Assert.Equal(10, bar.Close));
            Assert.Equal([boundary, Cutoff], progress.Ends);
        });
    }

    /// <summary>Conflicting observations fail the range without discarding the session.</summary>
    [Fact(Timeout = 10000)]
    public async Task RejectsConflictingOverlap()
    {
        await RunAsync(async (client, stream) =>
        {
            Task<IReadOnlyList<HistoricalBar>> result = client.GetHistoricalRangeAsync(
                StockContract, RangeStart, Cutoff, Limit, AdvanceAsync, cancellationToken: TestContext.Current.CancellationToken);
            DateTimeOffset shared = Cutoff.AddDays(-1).AddMinutes(-5);
            await PageAsync(stream, await RangeRequestAsync(stream, result), Observation(shared));
            await PageAsync(stream, await RangeRequestAsync(stream, result, "20260105-21:00:00"), Observation(shared, 11));
            InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(() => result);
            Assert.Equal("Conflicting historical bars at 2026-01-04 20:55:00Z.", error.Message);
            Assert.False(client.Disconnected.IsCompleted);
        });
    }

    /// <summary>An empty page still advances the cursor. Later Gateway failures propagate.</summary>
    [Fact(Timeout = 10000)]
    public async Task AdvancesAcrossEmptyPages()
    {
        await RunAsync(async (client, stream) =>
        {
            Task<IReadOnlyList<HistoricalBar>> result = client.GetHistoricalRangeAsync(
                StockContract, RangeStart, Cutoff.AddDays(4), Limit, AdvanceAsync, cancellationToken: TestContext.Current.CancellationToken);
            await HistoryEndAsync(stream, await RangeRequestAsync(stream, result));
            await PageAsync(stream, await RangeRequestAsync(stream, result, "20260108-21:00:00"), Observation(Cutoff));
            int third = await RangeRequestAsync(stream, result, "20260109-21:00:00");
            await SendAsync(stream, 4, new Wire.ErrorMessage { Id = third, ErrorCode = 162 });
            Assert.Equal(162, (await Assert.ThrowsAsync<IbkrRequestException>(() => result)).ErrorCode);
        });
    }

    /// <summary>Cancellation between pages prevents another request.</summary>
    [Fact(Timeout = 10000)]
    public async Task CancelsRangeBetweenPages()
    {
        await RunAsync(async (client, stream) =>
        {
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            PageDelay delay = new(stop.Token);
            Task<IReadOnlyList<HistoricalBar>> result = client.GetHistoricalRangeAsync(
                StockContract, RangeStart, Cutoff, Limit, delay.PauseAsync, cancellationToken: stop.Token);
            await HistoryEndAsync(stream, await RangeRequestAsync(stream, result));
            await delay.WaitForPauseAsync(stream, result);
            await stop.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result);
            Assert.False(stream.DataAvailable);
        });
    }

    /// <summary>Invalid ranges fail locally. An exact four-day range uses one request.</summary>
    [Fact(Timeout = 10000)]
    public async Task ValidatesRange()
    {
        await RunAsync(async (client, stream) =>
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            await Assert.ThrowsAsync<ArgumentNullException>(() => HistoricalRanges.GetHistoricalRangeAsync(
                null!, StockContract, RangeStart, Cutoff, Limit, cancellationToken: token));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.GetHistoricalRangeAsync(
                StockContract, Cutoff, Cutoff, Limit, cancellationToken: token));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.GetHistoricalRangeAsync(
                StockContract, Cutoff, RangeStart, Limit, cancellationToken: token));
            Task<IReadOnlyList<HistoricalBar>> result = client.GetHistoricalRangeAsync(
                StockContract, RangeStart, Cutoff.AddDays(-1), Limit, cancellationToken: token);
            await HistoryEndAsync(stream, await RangeRequestAsync(stream, result));
            Assert.Empty(await result);
        });
    }
}
