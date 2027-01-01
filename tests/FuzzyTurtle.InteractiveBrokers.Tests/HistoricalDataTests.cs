using System.Buffers.Binary;
using System.Net.Sockets;
using Xunit;
using Wire = IBApi.protobuf;

namespace FuzzyTurtle.InteractiveBrokers.Tests;

public sealed partial class GatewayTests
{
    private static readonly IbkrContract StockContract = new(123, "SPY", "USD", "SMART", "ARCA", "STK", "SPY");
    private static readonly DateTimeOffset Cutoff = new(2026, 1, 5, 16, 0, 0, TimeSpan.FromHours(-5));

    private static async Task<int> HistoryRequestAsync(NetworkStream stream, string size = "5 mins", string source = "TRADES",
        string end = "20260105-21:00:00", string duration = "3 D")
    {
        byte[] bytes = await ReadAsync(stream);
        Assert.Equal(220, BinaryPrimitives.ReadInt32BigEndian(bytes));
        Wire.HistoricalDataRequest query = Wire.HistoricalDataRequest.Parser.ParseFrom(bytes[4..]);
        Assert.Equal(123, query.Contract.ConId);
        Assert.Equal("SPY", query.Contract.Symbol);
        Assert.Equal("SMART", query.Contract.Exchange);
        Assert.Equal("ARCA", query.Contract.PrimaryExch);
        Assert.Equal("USD", query.Contract.Currency);
        Assert.Equal("STK", query.Contract.SecType);
        Assert.Equal("SPY", query.Contract.TradingClass);
        Assert.Equal(end, query.EndDateTime);
        Assert.Equal(duration, query.Duration);
        Assert.Equal(size, query.BarSizeSetting);
        Assert.Equal(source, query.WhatToShow);
        Assert.True(query.UseRTH);
        Assert.Equal(2, query.FormatDate);
        Assert.False(query.KeepUpToDate);
        return query.ReqId;
    }

    private static Task HistoryEndAsync(NetworkStream stream, int id)
    {
        return SendAsync(stream, 108, new Wire.HistoricalDataEnd { ReqId = id });
    }

    /// <summary>History and contract resolution share the same session and ID sequence.</summary>
    [Fact(Timeout = 10000)]
    public async Task CollectsBarsThroughEndMarker()
    {
        await RunAsync(async (client, stream) =>
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            Task<IReadOnlyList<HistoricalBar>> history = client.GetHistoricalBarsAsync(StockContract, Cutoff, 3, Limit, token);
            Task<IbkrContract> lookup = client.ResolveContractAsync(Spy, Limit, token);
            int id = await HistoryRequestAsync(stream);
            int other = await RequestAsync(stream, Spy);
            Assert.NotEqual(id, other);
            await SendAsync(stream, 17, new Wire.HistoricalData
            {
                ReqId = id,
                HistoricalDataBars = { new Wire.HistoricalDataBar
                {
                    Date = "300",
                    Open = 10,
                    High = 12,
                    Low = 9,
                    Close = 11,
                    Volume = "124.5",
                    WAP = "10.25",
                    BarCount = 4
                } }
            });
            await MatchAsync(stream, other, 123);
            await EndAsync(stream, other);
            Assert.Equal(StockContract, await lookup);
            Assert.False(history.IsCompleted);
            await SendAsync(stream, 17, new Wire.HistoricalData
            {
                ReqId = id,
                HistoricalDataBars = { new Wire.HistoricalDataBar { Date = "900" } }
            });
            await HistoryEndAsync(stream, id);
            Assert.Collection(await history,
                bar => Assert.Equal(new HistoricalBar(DateTimeOffset.FromUnixTimeSeconds(300), 10, 12, 9, 11, 124.5m, 10.25m, 4), bar),
                bar => Assert.Equal(new HistoricalBar(DateTimeOffset.FromUnixTimeSeconds(900), null, null, null, null, null, null, null), bar));
        });
    }

    /// <summary>Cancellation retires only the intended history request.</summary>
    [Fact(Timeout = 10000)]
    public async Task CancelsHistory()
    {
        await RunAsync(async (client, stream) =>
        {
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            Task<IReadOnlyList<HistoricalBar>> first = client.GetHistoricalBarsAsync(StockContract, Cutoff, 3, Limit, stop.Token);
            int id = await HistoryRequestAsync(stream);
            await stop.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
            byte[] bytes = await ReadAsync(stream);
            Assert.Equal(225, BinaryPrimitives.ReadInt32BigEndian(bytes));
            Assert.Equal(id, Wire.CancelHistoricalData.Parser.ParseFrom(bytes[4..]).ReqId);
            Task<IReadOnlyList<HistoricalBar>> next = client.GetHistoricalBarsAsync(StockContract, Cutoff, 3, Limit, TestContext.Current.CancellationToken);
            int nextId = await HistoryRequestAsync(stream);
            await HistoryEndAsync(stream, id);
            await HistoryEndAsync(stream, nextId);
            Assert.Empty(await next);
        });
    }

    /// <summary>Bad timestamps and Gateway errors do not terminate the reader.</summary>
    [Fact(Timeout = 10000)]
    public async Task IsolatesHistoryFailures()
    {
        await RunAsync(async (client, stream) =>
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            Task<IReadOnlyList<HistoricalBar>> bad = client.GetHistoricalBarsAsync(StockContract, Cutoff, 3, Limit, token);
            int id = await HistoryRequestAsync(stream);
            await SendAsync(stream, 17, new Wire.HistoricalData
            {
                ReqId = id,
                HistoricalDataBars = { new Wire.HistoricalDataBar { Date = "bad" } }
            });
            await HistoryEndAsync(stream, id);
            await Assert.ThrowsAsync<FormatException>(() => bad);
            Task<IReadOnlyList<HistoricalBar>> denied = client.GetHistoricalBarsAsync(StockContract, Cutoff, 3, Limit, token);
            int other = await HistoryRequestAsync(stream);
            await SendAsync(stream, 4, new Wire.ErrorMessage { Id = other, ErrorCode = 162 });
            Assert.Equal(162, (await Assert.ThrowsAsync<IbkrRequestException>(() => denied)).ErrorCode);
            Assert.False(client.Disconnected.IsCompleted);
        });
    }

    /// <summary>A timeout cancels history on the wire. A disconnect fails outstanding work.</summary>
    [Fact(Timeout = 10000)]
    public async Task TimesOutAndDisconnectsHistory()
    {
        await RunAsync(async (client, stream) =>
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            Task<IReadOnlyList<HistoricalBar>> slow = client.GetHistoricalBarsAsync(StockContract, Cutoff, 3, TimeSpan.FromMilliseconds(200), token);
            int id = await HistoryRequestAsync(stream);
            await Assert.ThrowsAsync<TimeoutException>(() => slow);
            byte[] cancel = await ReadAsync(stream);
            Assert.Equal(id, Wire.CancelHistoricalData.Parser.ParseFrom(cancel[4..]).ReqId);
            Task<IReadOnlyList<HistoricalBar>> pending = client.GetHistoricalBarsAsync(StockContract, Cutoff, 3, Limit, token);
            await HistoryRequestAsync(stream);
            stream.Close();
            await Assert.ThrowsAsync<IOException>(() => pending);
        });
    }

    /// <summary>Invalid inputs fail before sending anything.</summary>
    [Fact(Timeout = 10000)]
    public async Task ValidatesHistory()
    {
        await RunAsync(async (client, stream) =>
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            await Assert.ThrowsAsync<ArgumentNullException>(() => client.GetHistoricalBarsAsync(null!, Cutoff, 3, Limit, token));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.GetHistoricalBarsAsync(StockContract with { ContractId = 0 }, Cutoff, 3, Limit, token));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.GetHistoricalBarsAsync(StockContract, Cutoff, 0, Limit, token));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.GetHistoricalBarsAsync(StockContract, Cutoff, 3, TimeSpan.Zero, token));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetHistoricalBarsAsync(StockContract, Cutoff, 3, Limit, new CancellationToken(true)));
            Assert.False(stream.DataAvailable);
        });
    }
}
