using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Xunit;

namespace FuzzyTurtle.InteractiveBrokers.Tests;

/// <summary>Exercises the actual SDK against a synthetic Gateway on an ephemeral loopback port.</summary>
public sealed class ConnectionTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);
    private const string Accounts = "15\01\0DU123,DU456,\0";
    private const string Id = "9\01\042\0";

    private static async Task SendAsync(NetworkStream stream, string payload)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(payload);
        byte[] length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, bytes.Length);
        await stream.WriteAsync(length, TestContext.Current.CancellationToken);
        await stream.WriteAsync(bytes, TestContext.Current.CancellationToken);
    }

    private static async Task<string> ReceiveAsync(NetworkStream stream)
    {
        byte[] size = new byte[4];
        await stream.ReadExactlyAsync(size, TestContext.Current.CancellationToken);
        byte[] message = new byte[BinaryPrimitives.ReadInt32BigEndian(size)];
        await stream.ReadExactlyAsync(message, TestContext.Current.CancellationToken);
        return Encoding.ASCII.GetString(message);
    }

    private static async Task<NetworkStream> HandshakeAsync(TcpClient peer)
    {
        NetworkStream stream = peer.GetStream();
        byte[] header = new byte[4];
        await stream.ReadExactlyAsync(header, TestContext.Current.CancellationToken);
        Assert.Equal("API\0", Encoding.ASCII.GetString(header));
        Assert.StartsWith("v100..", await ReceiveAsync(stream), StringComparison.Ordinal);
        await SendAsync(stream, "150\020260101 12:00:00 UTC\0");
        Assert.Equal("71\02\037\0\0", await ReceiveAsync(stream));
        return stream;
    }

    private static Task<IbkrClient> Connect(TcpListener listener, CancellationToken token)
    {
        listener.Start();
        return IbkrClient.ConnectAsync(((IPEndPoint)listener.LocalEndpoint).Port, 37, Limit, token);
    }

    /// <summary>Both callbacks are required, in either order, and disposal closes the socket.</summary>
    [Theory(Timeout = 10000)]
    [InlineData(Accounts, Id)]
    [InlineData(Id, Accounts)]
    public async Task ConnectsAndDisposes(string first, string second)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        Task<IbkrClient> pending = Connect(listener, TestContext.Current.CancellationToken);
        using TcpClient peer = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        NetworkStream stream = await HandshakeAsync(peer);
        await SendAsync(stream, first);
        await SendAsync(stream, second);
        await using IbkrClient client = await pending;
        Assert.False(client.Disconnected.IsCompleted);
        await client.DisposeAsync();
        Assert.True(client.Disconnected.IsCompletedSuccessfully);
        Assert.Equal(0, await stream.ReadAsync(new byte[1], TestContext.Current.CancellationToken));
    }

    /// <summary>Missing or mixed account lists fail closed.</summary>
    [Theory(Timeout = 10000)]
    [InlineData("")]
    [InlineData("DU123,U123")]
    [InlineData("du123")]
    public async Task RejectsAccounts(string accounts)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        Task<IbkrClient> pending = Connect(listener, TestContext.Current.CancellationToken);
        using TcpClient peer = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        NetworkStream stream = await HandshakeAsync(peer);
        await SendAsync(stream, Id);
        await SendAsync(stream, $"15\01\0{accounts}\0");
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => pending);
        Assert.Equal("Expected only paper accounts.", error.Message);
        Assert.Equal(0, await stream.ReadAsync(new byte[1], TestContext.Current.CancellationToken));
    }

    /// <summary>Farm notifications allow the handshake to proceed. Client ID conflicts terminate it.</summary>
    [Fact(Timeout = 10000)]
    public async Task ReportsGatewayError()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        Task<IbkrClient> pending = Connect(listener, TestContext.Current.CancellationToken);
        using TcpClient peer = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        NetworkStream stream = await HandshakeAsync(peer);
        foreach (int code in new[] { 2104, 2106, 2107, 2108, 2158, 326 })
        {
            await SendAsync(stream, $"4\02\0-1\0{code}\0private\0");
        }

        IOException error = await Assert.ThrowsAsync<IOException>(() => pending);
        Assert.Equal("Gateway error 326.", error.Message);
    }

    /// <summary>Remote loss terminates a ready connection.</summary>
    [Fact(Timeout = 10000)]
    public async Task DetectsLoss()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        Task<IbkrClient> pending = Connect(listener, TestContext.Current.CancellationToken);
        using TcpClient peer = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        NetworkStream stream = await HandshakeAsync(peer);
        await SendAsync(stream, Id);
        await SendAsync(stream, Accounts);
        await using IbkrClient client = await pending;
        peer.Close();
        await client.Disconnected;
    }

    /// <summary>One callback followed by EOF cannot produce a session.</summary>
    [Theory(Timeout = 10000)]
    [InlineData(Accounts)]
    [InlineData(Id)]
    public async Task RequiresBothMessages(string message)
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        Task<IbkrClient> pending = Connect(listener, TestContext.Current.CancellationToken);
        using TcpClient peer = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        await SendAsync(await HandshakeAsync(peer), message);
        peer.Close();
        IOException error = await Assert.ThrowsAsync<IOException>(() => pending);
        Assert.Equal("Gateway disconnected during handshake.", error.Message);
    }

    /// <summary>Cancellation closes a socket blocked on the first SDK read.</summary>
    [Fact(Timeout = 10000)]
    public async Task CancelsHandshake()
    {
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using TcpListener listener = new(IPAddress.Loopback, 0);
        Task<IbkrClient> pending = Connect(listener, stop.Token);
        using TcpClient peer = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        NetworkStream stream = peer.GetStream();
        await stream.ReadExactlyAsync(new byte[4], TestContext.Current.CancellationToken);
        await ReceiveAsync(stream);
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.True(peer.Client.Poll(TimeSpan.FromSeconds(1), SelectMode.SelectRead));
        Assert.Equal(0, await stream.ReadAsync(new byte[1], TestContext.Current.CancellationToken));
    }

    /// <summary>A silent peer cannot block indefinitely.</summary>
    [Fact(Timeout = 10000)]
    public async Task TimesOut()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        Task<IbkrClient> pending = IbkrClient.ConnectAsync(
            ((IPEndPoint)listener.LocalEndpoint).Port, 37, TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);
        using TcpClient peer = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        NetworkStream stream = await HandshakeAsync(peer);
        await Assert.ThrowsAsync<TimeoutException>(() => pending);
        Assert.True(peer.Client.Poll(TimeSpan.FromSeconds(1), SelectMode.SelectRead));
        Assert.Equal(0, await stream.ReadAsync(new byte[1], TestContext.Current.CancellationToken));
    }

    /// <summary>Reject invalid inputs before opening a connection.</summary>
    [Fact]
    public async Task ValidatesArguments()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => IbkrClient.ConnectAsync(0, Limit, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => IbkrClient.ConnectAsync(37, TimeSpan.Zero, TestContext.Current.CancellationToken));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => IbkrClient.ConnectAsync(0, Limit, new CancellationToken(true)));
    }

    /// <summary>A failed TCP connection is reported immediately.</summary>
    [Fact(Timeout = 10000)]
    public async Task RefusedConnection()
    {
        using Socket port = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        port.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        await Assert.ThrowsAsync<SocketException>(() => IbkrClient.ConnectAsync(
            ((IPEndPoint)port.LocalEndPoint!).Port, 37, Limit, TestContext.Current.CancellationToken));
    }
}
