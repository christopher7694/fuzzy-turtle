using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Google.Protobuf;
using Xunit;
using Wire = IBApi.protobuf;

namespace FuzzyTurtle.InteractiveBrokers.Tests;

/// <summary>Interleaves contract callbacks through the real SDK using a synthetic Protobuf peer.</summary>
public sealed class ContractTests
{
    private static readonly Stock Spy = new("SPY", "USD", "ARCA");
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private static async Task<byte[]> ReadAsync(NetworkStream stream)
    {
        byte[] size = new byte[4];
        await stream.ReadExactlyAsync(size, TestContext.Current.CancellationToken);
        byte[] body = new byte[BinaryPrimitives.ReadInt32BigEndian(size)];
        await stream.ReadExactlyAsync(body, TestContext.Current.CancellationToken);
        return body;
    }

    private static async Task SendAsync(NetworkStream stream, int code, IMessage message)
    {
        byte[] data = new byte[8 + message.CalculateSize()];
        BinaryPrimitives.WriteInt32BigEndian(data, data.Length - 4);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(4), 200 + code);
        message.WriteTo(data.AsSpan(8));
        await stream.WriteAsync(data, TestContext.Current.CancellationToken);
    }

    private static async Task RunAsync(Func<IbkrClient, NetworkStream, Task> test, int version = 215)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        Task<IbkrClient> opening = IbkrClient.ConnectAsync(((IPEndPoint)listener.LocalEndpoint).Port, 39, Limit, TestContext.Current.CancellationToken);
        using TcpClient peer = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        NetworkStream stream = peer.GetStream();
        await stream.ReadExactlyAsync(new byte[4], TestContext.Current.CancellationToken);
        await ReadAsync(stream);
        byte[] greeting = Encoding.ASCII.GetBytes($"{version}\020260101 12:00:00 UTC\0");
        byte[] header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, greeting.Length);
        await stream.WriteAsync(header, TestContext.Current.CancellationToken);
        await stream.WriteAsync(greeting, TestContext.Current.CancellationToken);
        await ReadAsync(stream);
        await SendAsync(stream, 15, new Wire.ManagedAccounts { AccountsList = "DU123" });
        await SendAsync(stream, 9, new Wire.NextValidId { OrderId = 100 });
        await using IbkrClient client = await opening;
        await test(client, stream);
    }

    private static async Task<int> RequestAsync(NetworkStream stream, Stock stock)
    {
        byte[] body = await ReadAsync(stream);
        Assert.Equal(209, BinaryPrimitives.ReadInt32BigEndian(body));
        Wire.ContractDataRequest request = Wire.ContractDataRequest.Parser.ParseFrom(body[4..]);
        Assert.Equal(stock.Symbol, request.Contract.Symbol);
        Assert.Equal(stock.Currency, request.Contract.Currency);
        Assert.Equal(stock.PrimaryExchange, request.Contract.PrimaryExch);
        Assert.Equal("STK", request.Contract.SecType);
        Assert.Equal("SMART", request.Contract.Exchange);
        return request.ReqId;
    }

    private static Task MatchAsync(NetworkStream stream, int id, int contractId)
    {
        return SendAsync(stream, 10, new Wire.ContractData
        {
            ReqId = id,
            Contract = new Wire.Contract
            {
                ConId = contractId,
                Symbol = "SPY",
                Currency = "USD",
                Exchange = "SMART",
                PrimaryExch = "ARCA",
                SecType = "STK",
                TradingClass = "SPY"
            },
            ContractDetails = new Wire.ContractDetails()
        });
    }

    private static Task EndAsync(NetworkStream stream, int id)
    {
        return SendAsync(stream, 52, new Wire.ContractDataEnd { ReqId = id });
    }

    /// <summary>Request IDs cannot wrap into the range reserved for session errors.</summary>
    [Fact]
    public void RejectsIdOverflow()
    {
        Assert.Throws<OverflowException>(() => ContractRequests.NextId(int.MaxValue));
    }

    /// <summary>Request errors, late callbacks and duplicate completion cannot affect another lookup.</summary>
    [Fact(Timeout = 10000)]
    public async Task RoutesInterleavedResponses()
    {
        await RunAsync(async (client, stream) =>
        {
            Stock other = new("XYZ", "CAD", "TSE");
            Task<IbkrContract> spy = client.ResolveContractAsync(Spy, Limit, TestContext.Current.CancellationToken);
            Task<IbkrContract> rejected = client.ResolveContractAsync(other, Limit, TestContext.Current.CancellationToken);
            int first = await RequestAsync(stream, Spy);
            int second = await RequestAsync(stream, other);
            Assert.Equal(1, first);
            Assert.Equal(2, second);
            await MatchAsync(stream, first, 123);
            Wire.ErrorMessage error = new()
            {
                Id = second,
                ErrorCode = 200,
                ErrorMsg = "private"
            };
            await SendAsync(stream, 4, error);
            IbkrRequestException failure = await Assert.ThrowsAsync<IbkrRequestException>(() => rejected);
            Assert.Equal(second, failure.RequestId);
            Assert.Equal(200, failure.ErrorCode);
            Assert.Equal("Gateway error 200 for request 2.", failure.Message);
            Assert.False(spy.IsCompleted);
            await SendAsync(stream, 4, error);
            await MatchAsync(stream, second, 456);
            await EndAsync(stream, second);
            await EndAsync(stream, first);
            Assert.Equal(new IbkrContract(123, "SPY", "USD", "SMART", "ARCA", "STK", "SPY"), await spy);

            // Completed requests must not leave cancellation messages on the wire.
            Task<IbkrContract> next = client.ResolveContractAsync(Spy, Limit, TestContext.Current.CancellationToken);
            int third = await RequestAsync(stream, Spy);
            await MatchAsync(stream, third, 123);
            await EndAsync(stream, third);
            Assert.Equal(123, (await next).ContractId);
        });
    }

    /// <summary>Do not return an unidentified contract.</summary>
    [Theory(Timeout = 10000)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task RejectsMissingIdentity(int contractId)
    {
        await RunAsync(async (client, stream) =>
        {
            Task<IbkrContract> result = client.ResolveContractAsync(Spy, Limit, TestContext.Current.CancellationToken);
            int id = await RequestAsync(stream, Spy);
            await MatchAsync(stream, id, contractId);
            await EndAsync(stream, id);
            InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(() => result);
            Assert.Equal("Missing IBKR contract ID.", error.Message);
        });
    }

    /// <summary>Before readiness even positive IDs can identify connection failures.</summary>
    [Fact]
    public void DistinguishesSessionErrors()
    {
        GatewayCallbacks opening = new();
        opening.error(37, 0, 326, "", "");
        Assert.IsType<IOException>(opening.Failure);
        GatewayCallbacks session = new();
        session.nextValidId(42);
        session.managedAccounts("DU123");
        session.error(0, 0, 1100, "", "");
        Assert.IsType<IOException>(session.Failure);
    }

    /// <summary>Wait for the end marker and require one result.</summary>
    [Theory(Timeout = 10000)]
    [InlineData(0)]
    [InlineData(2)]
    public async Task RequiresUniqueMatch(int count)
    {
        await RunAsync(async (client, stream) =>
        {
            Task<IbkrContract> result = client.ResolveContractAsync(Spy, Limit, TestContext.Current.CancellationToken);
            int id = await RequestAsync(stream, Spy);
            for (int i = 0; i < count; i++)
            {
                await MatchAsync(stream, id, 123 + i);
            }

            await EndAsync(stream, id);
            InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => result);
            Assert.Equal($"Expected one contract, received {count}.", error.Message);
        });
    }

    /// <summary>Local cancellation always retires the ID. Server cancellation starts with protocol 215.</summary>
    [Theory(Timeout = 10000)]
    [InlineData(214)]
    [InlineData(215)]
    public async Task CancelsAndIgnoresLateData(int version)
    {
        await RunAsync(async (client, stream) =>
        {
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            Task<IbkrContract> first = client.ResolveContractAsync(Spy, Limit, stop.Token);
            int id = await RequestAsync(stream, Spy);
            await stop.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
            if (version >= 215)
            {
                byte[] cancel = await ReadAsync(stream);
                Assert.Equal(106, BinaryPrimitives.ReadInt32BigEndian(cancel));
                Assert.Equal(id, Wire.CancelContractData.Parser.ParseFrom(cancel[4..]).ReqId);
            }

            Task<IbkrContract> next = client.ResolveContractAsync(Spy, Limit, TestContext.Current.CancellationToken);
            int nextId = await RequestAsync(stream, Spy);
            Assert.NotEqual(id, nextId);
            await MatchAsync(stream, id, 777);
            await EndAsync(stream, id);
            await MatchAsync(stream, nextId, 888);
            await EndAsync(stream, nextId);
            Assert.Equal(888, (await next).ContractId);
        }, version);
    }

    /// <summary>Timeout cancels a pending request without ending the session.</summary>
    [Fact(Timeout = 10000)]
    public async Task TimesOut()
    {
        await RunAsync(async (client, stream) =>
        {
            Task<IbkrContract> result = client.ResolveContractAsync(Spy, TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);
            int id = await RequestAsync(stream, Spy);
            await Assert.ThrowsAsync<TimeoutException>(() => result);
            byte[] cancel = await ReadAsync(stream);
            Assert.Equal(id, Wire.CancelContractData.Parser.ParseFrom(cancel[4..]).ReqId);
            Assert.False(client.Disconnected.IsCompleted);
        });
    }

    /// <summary>Closing the session fails all active requests and prevents new work.</summary>
    [Fact(Timeout = 10000)]
    public async Task Disconnects()
    {
        await RunAsync(async (client, stream) =>
        {
            Task<IbkrContract> first = client.ResolveContractAsync(Spy, Limit, TestContext.Current.CancellationToken);
            Task<IbkrContract> second = client.ResolveContractAsync(Spy, Limit, TestContext.Current.CancellationToken);
            await RequestAsync(stream, Spy);
            await RequestAsync(stream, Spy);
            stream.Close();
            await client.Disconnected;
            foreach (Task<IbkrContract> request in new[] { first, second })
            {
                IOException error = await Assert.ThrowsAsync<IOException>(() => request);
                Assert.Equal("Gateway disconnected during contract resolution.", error.Message);
            }

            await Assert.ThrowsAsync<ObjectDisposedException>(() => client.ResolveContractAsync(Spy, Limit, TestContext.Current.CancellationToken));
        });
    }

    /// <summary>Invalid requests never reach the wire.</summary>
    [Fact(Timeout = 10000)]
    public async Task RejectsInvalidRequests()
    {
        await RunAsync(async (client, stream) =>
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() => client.ResolveContractAsync(null!, Limit, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<ArgumentException>(() => client.ResolveContractAsync(Spy with { Symbol = "" }, Limit, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<ArgumentException>(() => client.ResolveContractAsync(Spy with { Currency = " " }, Limit, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<ArgumentException>(() => client.ResolveContractAsync(Spy with { PrimaryExchange = "" }, Limit, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.ResolveContractAsync(Spy, TimeSpan.Zero, TestContext.Current.CancellationToken));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ResolveContractAsync(Spy, Limit, new CancellationToken(true)));
            Assert.False(stream.DataAvailable);
        });
    }
}
