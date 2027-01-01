using System.Net;
using System.Net.Sockets;
using IBApi;

namespace FuzzyTurtle.InteractiveBrokers;

/// <summary>A single session with the local paper Gateway.</summary>
public sealed class IbkrClient : IAsyncDisposable
{
    private readonly TcpClient transport = new();
    private readonly GatewayCallbacks callbacks = new();
    private readonly EReaderMonitorSignal signal = new();
    private readonly GatewaySocket socket;

    private IbkrClient(int port, int clientId)
    {
        socket = new GatewaySocket(callbacks, signal, transport);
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
            await client.callbacks.Ready.Task.WaitAsync(timeout, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.None);
            return client;
        }
        catch
        {
            await client.Disconnect().ConfigureAwait(ConfigureAwaitOptions.None);
            throw;
        }
    }

    /// <summary>Resolves one SMART-routed stock or ETF. Zero or multiple matches fail the request.</summary>
    public Task<IbkrContract> ResolveContractAsync(Stock stock, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        return callbacks.Requests.ResolveAsync(socket, stock, timeout, cancellationToken);
    }

    /// <summary>Requests five-minute regular-hours trades ending at the given instant, including any partial bar.</summary>
    public Task<IReadOnlyList<HistoricalBar>> GetHistoricalBarsAsync(IbkrContract contract, DateTimeOffset end,
        int days, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        return callbacks.Requests.HistoryAsync(socket, contract, end, days, timeout, cancellationToken);
    }

    /// <summary>Requests regular trading sessions and their Gateway time zone for a resolved contract.</summary>
    public Task<HistoricalSchedule> GetHistoricalScheduleAsync(IbkrContract contract, DateTimeOffset end,
        int days, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        return callbacks.Requests.ScheduleAsync(socket, contract, end, days, timeout, cancellationToken);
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
            ReadMessages(port, clientId);
            callbacks.Ready.TrySetException(callbacks.Failure ?? new IOException("Gateway disconnected during handshake."));
        }
        catch (Exception error)
        {
            callbacks.Ready.TrySetException(error);
        }
        finally
        {
            callbacks.Requests.Close();
        }
    }

    private void ReadMessages(int port, int clientId)
    {
        socket.eConnect(IPAddress.Loopback.ToString(), port, clientId);
        EReader reader = new(socket, signal);
        // Read and dispatch on one worker so disposal can await the entire SDK loop.
        while (callbacks.Failure is null && reader.putMessageToQueue())
        {
            reader.processMsgs();
        }
    }

    private sealed class GatewaySocket(GatewayCallbacks callbacks, EReaderSignal signal, TcpClient transport)
        : EClientSocket(callbacks, signal)
    {
        protected override Stream createClientStream(string host, int port)
        {
            return transport.GetStream();
        }
    }
}
