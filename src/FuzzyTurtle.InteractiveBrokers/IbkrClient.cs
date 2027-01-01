using System.Net;
using System.Net.Sockets;
using IBApi;

namespace FuzzyTurtle.InteractiveBrokers;

/// <summary>A single session with the local paper Gateway.</summary>
public sealed class IbkrClient : IAsyncDisposable
{
    private readonly TcpClient transport = new();
    private readonly Handshake handshake = new();

    private IbkrClient(int port, int clientId)
    {
        Disconnected = Task.Factory.StartNew(
            () => Run(port, clientId), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    /// <summary>Completes when the session ends, including disposal or unexpected loss.</summary>
    public Task Disconnected
    {
        get;
    }

    /// <summary>Connects to local port 4002 and waits for both paper accounts and a valid ID.</summary>
    public static Task<IbkrClient> ConnectAsync(int clientId, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        return ConnectAsync(4002, clientId, timeout, cancellationToken);
    }

    internal static async Task<IbkrClient> ConnectAsync(int port, int clientId, TimeSpan timeout, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(clientId);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
        IbkrClient client = new(port, clientId);
        try
        {
            await client.handshake.Ready.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.None);
            return client;
        }
        catch
        {
            await client.Disconnect().ConfigureAwait(ConfigureAwaitOptions.None);
            throw;
        }
    }

    /// <summary>Interrupts a blocked SDK read and waits for the message loop to exit.</summary>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(Disconnect());
    }

    private Task Disconnect()
    {
        transport.Dispose();
        return Disconnected;
    }

    private void Run(int port, int clientId)
    {
        using TcpClient connection = transport;
        try
        {
            connection.Connect(IPAddress.Loopback, port);
            ReadMessages(connection.GetStream(), port, clientId);
            handshake.Ready.TrySetException(handshake.Failure ?? new IOException("Gateway disconnected during handshake."));
        }
        catch (Exception error)
        {
            handshake.Ready.TrySetException(error);
        }
    }

    private void ReadMessages(Stream stream, int port, int clientId)
    {
        EReaderMonitorSignal signal = new();
        GatewaySocket socket = new(handshake, signal, stream);
        socket.eConnect(IPAddress.Loopback.ToString(), port, clientId);
        EReader reader = new(socket, signal);
        // Read and dispatch on one worker so disposal can await the entire SDK loop.
        while (handshake.Failure is null && reader.putMessageToQueue())
        {
            reader.processMsgs();
        }
    }

    private sealed class GatewaySocket(Handshake callbacks, EReaderSignal signal, Stream stream)
        : EClientSocket(callbacks, signal)
    {
        protected override Stream createClientStream(string host, int port)
        {
            return stream;
        }
    }
}
