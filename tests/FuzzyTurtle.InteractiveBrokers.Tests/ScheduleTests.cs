using System.Buffers.Binary;
using Xunit;
using Wire = IBApi.protobuf;

namespace FuzzyTurtle.InteractiveBrokers.Tests;

public sealed partial class GatewayTests
{
    /// <summary>Resolve the Gateway alias even on systems without legacy zone files.</summary>
    [Theory]
    [InlineData("US/Eastern", "America/New_York")]
    [InlineData("Europe/London", "Europe/London")]
    public void ResolvesZoneAlias(string reported, string canonical)
    {
        Assert.Equal(canonical, ScheduleResponse.CanonicalZoneId(reported));
    }

    private static Wire.HistoricalSchedule Schedule(int id)
    {
        return new Wire.HistoricalSchedule
        {
            ReqId = id,
            StartDateTime = "20260306-00:00:00",
            EndDateTime = "20260309-16:00:00",
            TimeZone = "US/Eastern"
        };
    }

    /// <summary>Retain reference dates, early closes and the local offsets across a clock change.</summary>
    [Fact(Timeout = 10000)]
    public async Task ReadsScheduleAlongsideBars()
    {
        await RunAsync(async (client, stream) =>
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            Task<HistoricalSchedule> result = client.GetHistoricalScheduleAsync(StockContract, Cutoff, 3, Limit, token);
            int id = await HistoryRequestAsync(stream, "1 day", "SCHEDULE");
            Task<IReadOnlyList<HistoricalBar>> bars = client.GetHistoricalBarsAsync(StockContract, Cutoff, 3, Limit, token);
            int other = await HistoryRequestAsync(stream);
            Assert.NotEqual(id, other);
            Wire.HistoricalSchedule reply = Schedule(id);
            reply.HistoricalSessions.Add(new Wire.HistoricalSession
            {
                RefDate = "20260306",
                StartDateTime = "20260306-09:30:00",
                EndDateTime = "20260306-13:00:00"
            });
            reply.HistoricalSessions.Add(new Wire.HistoricalSession
            {
                RefDate = "20260309",
                StartDateTime = "20260308-20:00:00",
                EndDateTime = "20260309-16:00:00"
            });
            await SendAsync(stream, 106, reply);
            HistoricalSchedule schedule = await result;
            Assert.False(bars.IsCompleted);
            await HistoryEndAsync(stream, other);
            Assert.Empty(await bars);
            Assert.Equal("US/Eastern", schedule.TimeZoneId);
            TimeSpan winter = TimeSpan.FromHours(-5);
            TimeSpan summer = TimeSpan.FromHours(-4);
            Assert.Equal(new DateTimeOffset(2026, 3, 6, 0, 0, 0, winter), schedule.Start);
            Assert.Equal(new DateTimeOffset(2026, 3, 9, 16, 0, 0, summer), schedule.End);
            Assert.Collection(schedule.Sessions,
                first =>
                {
                    Assert.Equal(winter, first.Start.Offset);
                    Assert.Equal(new TradingSession(new DateOnly(2026, 3, 6),
                        new DateTimeOffset(2026, 3, 6, 9, 30, 0, winter), new DateTimeOffset(2026, 3, 6, 13, 0, 0, winter)), first);
                },
                second =>
                {
                    Assert.Equal(summer, second.Start.Offset);
                    Assert.Equal(new TradingSession(new DateOnly(2026, 3, 9),
                        new DateTimeOffset(2026, 3, 8, 20, 0, 0, summer), schedule.End), second);
                });
        });
    }

    /// <summary>A bars end marker without a schedule cannot stand in for an empty schedule.</summary>
    [Fact(Timeout = 10000)]
    public async Task RejectsMissingSchedule()
    {
        await RunAsync(async (client, stream) =>
        {
            Task<HistoricalSchedule> result = client.GetHistoricalScheduleAsync(StockContract, Cutoff, 3, Limit, TestContext.Current.CancellationToken);
            int id = await HistoryRequestAsync(stream, "1 day", "SCHEDULE");
            await HistoryEndAsync(stream, id);
            await Assert.ThrowsAsync<InvalidOperationException>(() => result);
        });
    }

    /// <summary>An empty schedule does not imply any particular trading hours.</summary>
    [Fact(Timeout = 10000)]
    public async Task PreservesEmptySchedule()
    {
        await RunAsync(async (client, stream) =>
        {
            Task<HistoricalSchedule> result = client.GetHistoricalScheduleAsync(StockContract, Cutoff, 3, Limit, TestContext.Current.CancellationToken);
            int id = await HistoryRequestAsync(stream, "1 day", "SCHEDULE");
            await SendAsync(stream, 106, Schedule(id));
            Assert.Empty((await result).Sessions);
        });
    }

    /// <summary>Malformed sessions fail only their own request.</summary>
    [Theory(Timeout = 10000)]
    [InlineData("20260308-02:30:00", "20260308-04:00:00", "Schedule time has no unique UTC offset.")]
    [InlineData("20261101-01:30:00", "20261101-03:00:00", "Schedule time has no unique UTC offset.")]
    [InlineData("20260306-13:00:00", "20260306-13:00:00", "Expected a positive trading session duration.")]
    [InlineData("20260306-14:00:00", "20260306-13:00:00", "Expected a positive trading session duration.")]
    public async Task RejectsInvalidSession(string start, string end, string message)
    {
        await RunAsync(async (client, stream) =>
        {
            Task<HistoricalSchedule> result = client.GetHistoricalScheduleAsync(StockContract, Cutoff, 3, Limit, TestContext.Current.CancellationToken);
            Wire.HistoricalSchedule reply = Schedule(await HistoryRequestAsync(stream, "1 day", "SCHEDULE"));
            reply.HistoricalSessions.Add(new Wire.HistoricalSession { RefDate = "20260306", StartDateTime = start, EndDateTime = end });
            await SendAsync(stream, 106, reply);
            InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(() => result);
            Assert.Equal(message, error.Message);
            Assert.False(client.Disconnected.IsCompleted);
        });
    }

    /// <summary>Late schedules cannot satisfy another request after timeout or cancellation.</summary>
    [Theory(Timeout = 10000)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RetiresSchedule(bool cancel)
    {
        await RunAsync(async (client, stream) =>
        {
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            TimeSpan timeout = cancel ? Limit : TimeSpan.FromMilliseconds(200);
            Task<HistoricalSchedule> result = client.GetHistoricalScheduleAsync(StockContract, Cutoff, 3, timeout, stop.Token);
            int id = await HistoryRequestAsync(stream, "1 day", "SCHEDULE");
            if (cancel)
            {
                await stop.CancelAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => result);
            }
            else
            {
                await Assert.ThrowsAsync<TimeoutException>(() => result);
            }

            byte[] bytes = await ReadAsync(stream);
            Assert.Equal(225, BinaryPrimitives.ReadInt32BigEndian(bytes));
            Assert.Equal(id, Wire.CancelHistoricalData.Parser.ParseFrom(bytes[4..]).ReqId);
            Task<HistoricalSchedule> next = client.GetHistoricalScheduleAsync(StockContract, Cutoff, 3, Limit, TestContext.Current.CancellationToken);
            int other = await HistoryRequestAsync(stream, "1 day", "SCHEDULE");
            await SendAsync(stream, 106, Schedule(id));
            await SendAsync(stream, 4, new Wire.ErrorMessage { Id = other, ErrorCode = 162 });
            Assert.Equal(162, (await Assert.ThrowsAsync<IbkrRequestException>(() => next)).ErrorCode);
        });
    }
}
